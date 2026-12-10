using System.ClientModel;
using System.ClientModel.Primitives;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Options;
using OpenAI;

namespace MemeUp.AI.Routing;

public static class AiRegistration
{
    /// <summary>The named HttpClient used for a provider (tests swap its handler).</summary>
    public static string HttpClientName(string provider) => $"MemeUp.AI.{provider}";

    /// <summary>
    /// Registers one keyed <see cref="IChatClient"/> per <see cref="AiFeature"/>:
    /// <c>[FromKeyedServices(AiFeature.Tutor)] IChatClient tutor</c>.
    /// Each is an OpenAI-compatible client for the feature's provider and model, wrapped with
    /// OpenTelemetry (gen_ai spans) and logging. Unconfigured features resolve to a client that
    /// fails on use, so the app runs without keys until a feature is needed.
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

        // One HttpClient per provider. Model calls take far longer than the 10 s attempt timeout of the
        // standard resilience handler that ServiceDefaults adds to every client, so it is replaced here;
        // retries and fallback for AI are a separate concern (see #10).
        var providers = builder.Configuration.GetSection($"{AiOptions.SectionName}:Providers").GetChildren().Select(c => c.Key);
        foreach (var provider in providers)
        {
#pragma warning disable EXTEXP0001 // Experimental, but the documented way to opt one client out of the defaults.
            services.AddHttpClient(HttpClientName(provider), http => http.Timeout = TimeSpan.FromMinutes(2))
                .RemoveAllResilienceHandlers();
#pragma warning restore EXTEXP0001
        }

        foreach (var feature in Enum.GetValues<AiFeature>())
        {
            services.AddKeyedChatClient(feature, sp => CreateClient(sp, feature))
                .UseOpenTelemetry(sourceName: AiTelemetry.SourceName, configure: otel => otel.EnableSensitiveData = false)
                .UseLogging();
        }

        return builder;
    }

    private static IChatClient CreateClient(IServiceProvider sp, AiFeature feature)
    {
        var options = sp.GetRequiredService<IOptions<AiOptions>>().Value;
        if (!options.Features.TryGetValue(feature, out var route))
        {
            return new UnavailableChatClient(feature);
        }

        var provider = options.Providers[route.Provider];
        var http = sp.GetRequiredService<IHttpClientFactory>().CreateClient(HttpClientName(route.Provider));
        var client = new OpenAIClient(
            new ApiKeyCredential(string.IsNullOrEmpty(provider.ApiKey) ? "unset" : provider.ApiKey),
            new OpenAIClientOptions { Endpoint = provider.Endpoint, Transport = new HttpClientPipelineTransport(http) });

        return client.GetChatClient(route.Model).AsIChatClient();
    }
}
