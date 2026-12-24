using System.ClientModel;
using System.ClientModel.Primitives;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Http.Resilience;
using MemeUp.AI.Budget;
using MemeUp.AI.Resilience;
using MemeUp.AI.Telemetry;
using Microsoft.Extensions.Options;
using OpenAI;

namespace MemeUp.AI.Routing;

public static class AiRegistration
{
    /// <summary>The named HttpClient used for a provider (tests swap its handler).</summary>
    public static string HttpClientName(string provider) => $"MemeUp.AI.{provider}";

    /// <summary>
    /// Registers one keyed <see cref="IChatClient"/> per <see cref="AiFeature"/>:
    /// <c>[FromKeyedServices(AiFeature.Tutor)] IChatClient tutor</c>. Per feature, outer to inner:
    /// <code>
    /// logging → feature span → failover(primary, fallback?)
    ///   → per target: resilience (retry, breaker, timeout) → budget guard → gen_ai span → OpenAI-compatible client
    /// </code>
    /// Unconfigured features resolve to a client that fails on use, so the app runs without keys.
    /// </summary>
    public static IHostApplicationBuilder AddMemeUpAI(this IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        var services = builder.Services;

        services.AddOptions<AiOptions>()
            .Bind(builder.Configuration.GetSection(AiOptions.SectionName))
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<AiOptions>, AiOptionsValidator>();
        services.AddSingleton<IAiCatalog, AiCatalog>();
        services.AddSingleton<Prompts.IPromptLibrary, Prompts.EmbeddedPromptLibrary>();
        builder.AddLangfuseExport();
        services.AddOptions<AiResilienceOptions>().Bind(builder.Configuration.GetSection(AiResilienceOptions.SectionName));
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<AiResiliencePipelines>();
        services.AddOptions<AiBudgetOptions>().Bind(builder.Configuration.GetSection(AiBudgetOptions.SectionName));
        services.AddOptions<AiPricingOptions>().Bind(builder.Configuration.GetSection(AiPricingOptions.SectionName));
        services.TryAddSingleton<IAiUsageStore, InMemoryAiUsageStore>(); // the app registers a PostgreSQL store
        services.AddSingleton<AiBudgetGate>();

        // One HttpClient per provider. Model calls take far longer than the 10 s attempt timeout of the
        // standard resilience handler that ServiceDefaults adds to every client, so it is removed here;
        // AI calls get their own pipeline per model target instead (AiResiliencePipelines).
        var providers = builder.Configuration.GetSection($"{AiOptions.SectionName}:Providers").GetChildren().Select(c => c.Key);
        foreach (var provider in providers)
        {
#pragma warning disable EXTEXP0001 // Experimental, but the documented way to opt one client out of the defaults.
            services.AddHttpClient(HttpClientName(provider), http => http.Timeout = TimeSpan.FromMinutes(2))
                .RemoveAllResilienceHandlers();
#pragma warning restore EXTEXP0001
        }

        foreach (var feature in Enum.GetValues<AiFeature>().Where(f => !ImageFeatures.Contains(f)))
        {
            // ChatClientBuilder: the first Use is the outermost layer.
            services.AddKeyedChatClient(feature, sp => CreateClient(sp, feature))
                .UseLogging()
                .Use((inner, sp) => new FeatureActivityChatClient(
                    inner, feature, sp.GetRequiredService<IOptions<AiOptions>>().Value.Features.GetValueOrDefault(feature)));
        }

#pragma warning disable MEAI001 // IImageGenerator is experimental in Microsoft.Extensions.AI 10.x
        foreach (var feature in ImageFeatures)
        {
            // resilience + span → budget guard → OpenAI-compatible images endpoint
            services.AddKeyedSingleton<IImageGenerator>(feature, (sp, _) => CreateImageGenerator(sp, feature));
        }
#pragma warning restore MEAI001

        return builder;
    }

    /// <summary>Features routed to an image model (OpenAI-compatible <c>/images/generations</c>), not a chat model.</summary>
    public static readonly IReadOnlySet<AiFeature> ImageFeatures = new HashSet<AiFeature> { AiFeature.Illustration };

#pragma warning disable MEAI001
    private static IImageGenerator CreateImageGenerator(IServiceProvider sp, AiFeature feature)
    {
        var options = sp.GetRequiredService<IOptions<AiOptions>>().Value;
        if (!options.Features.TryGetValue(feature, out var route))
        {
            return new UnavailableImageGenerator(feature);
        }

        var generator = CreateOpenAIClient(sp, options, route).GetImageClient(route.Model).AsIImageGenerator();
        var guarded = ActivatorUtilities.CreateInstance<BudgetGuardImageGenerator>(sp, generator, feature, route.Model);
        return new ResilientImageGenerator(
            guarded, sp.GetRequiredService<AiResiliencePipelines>().For(route.Provider, route.Model), feature, route.Provider, route.Model);
    }
#pragma warning restore MEAI001

    private static OpenAIClient CreateOpenAIClient(IServiceProvider sp, AiOptions options, AiTarget target)
    {
        var provider = options.Providers[target.Provider];
        var http = sp.GetRequiredService<IHttpClientFactory>().CreateClient(HttpClientName(target.Provider));
        return new OpenAIClient(
            new ApiKeyCredential(string.IsNullOrEmpty(provider.ApiKey) ? "unset" : provider.ApiKey),
            new OpenAIClientOptions
            {
                Endpoint = provider.Endpoint,
                Transport = new HttpClientPipelineTransport(http),
                RetryPolicy = new ClientRetryPolicy(maxRetries: 0), // retries live in our pipeline, not twice
            });
    }

    private static IChatClient CreateClient(IServiceProvider sp, AiFeature feature)
    {
        var options = sp.GetRequiredService<IOptions<AiOptions>>().Value;
        if (!options.Features.TryGetValue(feature, out var route))
        {
            return new UnavailableChatClient(feature);
        }

        AiTarget[] targets = route.Fallback is { } fallback ? [route, fallback] : [route];
        var clients = targets.Select(t => CreateTargetClient(sp, options, feature, t)).ToArray();
        return clients.Length == 1 ? clients[0] : new FeatureFailoverChatClient(clients);
    }

    private static ResilientChatClient CreateTargetClient(IServiceProvider sp, AiOptions options, AiFeature feature, AiTarget target)
    {
        var client = CreateOpenAIClient(sp, options, target);

        // The gen_ai span sits inside the resilience pipeline: every attempt, retry or fallback is its own span.
        var traced = client.GetChatClient(target.Model).AsIChatClient()
            .AsBuilder()
            .UseOpenTelemetry(sourceName: AiTelemetry.SourceName, configure: otel => otel.EnableSensitiveData = false)
            .Build(sp);

        // Inside the pipeline: every attempt is checked and charged.
        var guarded = ActivatorUtilities.CreateInstance<BudgetGuardChatClient>(sp, traced, feature, target.Model);

        return new ResilientChatClient(guarded, sp.GetRequiredService<AiResiliencePipelines>().For(target.Provider, target.Model));
    }
}
