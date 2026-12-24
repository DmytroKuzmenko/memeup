using MemeUp.AI.Routing;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace MemeUp.AI.Tests;

public sealed class ModelRoutingTests
{
    private static readonly Dictionary<string, string?> TwoProviders = new()
    {
        ["AI:Providers:deepseek:Endpoint"] = "https://api.deepseek.example/v1",
        ["AI:Providers:deepseek:ApiKey"] = "ds-key",
        ["AI:Providers:openrouter:Endpoint"] = "https://openrouter.example/api/v1",
        ["AI:Providers:openrouter:ApiKey"] = "or-key",
        ["AI:Features:TaskGeneration:Provider"] = "deepseek",
        ["AI:Features:TaskGeneration:Model"] = "deepseek-chat",
        ["AI:Features:Tutor:Provider"] = "openrouter",
        ["AI:Features:Tutor:Model"] = "vendor/small-model",
        ["AI:Pricing:Models:deepseek-chat:InputPerMillion"] = "0",
        ["AI:Pricing:Models:deepseek-chat:OutputPerMillion"] = "0",
        ["AI:Pricing:Models:vendor/small-model:InputPerMillion"] = "0",
        ["AI:Pricing:Models:vendor/small-model:OutputPerMillion"] = "0",
    };

    private static (IHost Host, Dictionary<string, FakeProviderHandler> Handlers) Build(Dictionary<string, string?> settings)
    {
        var builder = Host.CreateApplicationBuilder();
        builder.Configuration.Sources.Clear();
        builder.Configuration.AddInMemoryCollection(settings);
        builder.AddMemeUpAI();

        var handlers = new Dictionary<string, FakeProviderHandler>();
        foreach (var provider in new[] { "deepseek", "openrouter" })
        {
            var handler = handlers[provider] = new FakeProviderHandler();
            builder.Services.AddHttpClient(AiRegistration.HttpClientName(provider))
                .ConfigurePrimaryHttpMessageHandler(() => handler);
        }

        return (builder.Build(), handlers);
    }

    [Fact]
    public async Task Each_feature_calls_its_own_provider_and_model()
    {
        var (host, handlers) = Build(TwoProviders);
        using var _ = host;

        var tasks = host.Services.GetRequiredKeyedService<IChatClient>(AiFeature.TaskGeneration);
        var tutor = host.Services.GetRequiredKeyedService<IChatClient>(AiFeature.Tutor);
        var taskReply = await tasks.GetResponseAsync("Erzeuge Aufgaben");
        await tutor.GetResponseAsync("Warum ist das lustig?");

        var ds = Assert.Single(handlers["deepseek"].Requests);
        var or = Assert.Single(handlers["openrouter"].Requests);
        Assert.Equal(("api.deepseek.example", "deepseek-chat", "Bearer ds-key"), (ds.Uri.Host, ds.Body["model"]!.GetValue<string>(), ds.Authorization));
        Assert.Equal(("openrouter.example", "vendor/small-model", "Bearer or-key"), (or.Uri.Host, or.Body["model"]!.GetValue<string>(), or.Authorization));
        Assert.Equal("Hallo", taskReply.Text);
        Assert.Equal(15, taskReply.Usage?.TotalTokenCount);
    }

    [Fact]
    public async Task An_unconfigured_feature_resolves_but_fails_on_use_with_a_clear_message()
    {
        var (host, _) = Build(TwoProviders);
        using var _h = host;

        var critic = host.Services.GetRequiredKeyedService<IChatClient>(AiFeature.Critic);
        var error = await Assert.ThrowsAsync<AiFeatureUnavailableException>(() => critic.GetResponseAsync("check"));

        Assert.Equal(AiFeature.Critic, error.Feature);
        Assert.Contains("AI:Features:Critic", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_route_to_an_unknown_provider_fails_start_up()
    {
        var settings = new Dictionary<string, string?>(TwoProviders)
        {
            ["AI:Features:Critic:Provider"] = "nowhere",
            ["AI:Features:Critic:Model"] = "x",
        };
        var (host, _) = Build(settings);
        using var _h = host;

        var error = Assert.Throws<OptionsValidationException>(() => host.Services.GetRequiredService<IOptions<AiOptions>>().Value);
        Assert.Contains("'nowhere' is not configured", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void The_catalog_lists_every_feature_and_its_route()
    {
        var (host, _) = Build(TwoProviders);
        using var _h = host;

        var catalog = host.Services.GetRequiredService<IAiCatalog>().Features;

        Assert.Equal(Enum.GetValues<AiFeature>().Length, catalog.Count);
        Assert.Contains(new AiFeatureInfo(AiFeature.Tutor, true, "openrouter", "vendor/small-model"), catalog);
        Assert.Contains(new AiFeatureInfo(AiFeature.MemeAnalysis, false, null, null), catalog);
    }

    [Fact]
    public async Task Calls_emit_gen_ai_spans_without_message_content()
    {
        using var collector = new SpanCollector();
        var (host, _) = Build(TwoProviders);
        using var _h = host;
        await host.Services.GetRequiredKeyedService<IChatClient>(AiFeature.TaskGeneration).GetResponseAsync("secret learner text");
        var spans = collector.Spans;

        var feature = Assert.Single(spans, s => s.GetTagItem("memeup.ai.feature") is not null);
        var span = Assert.Single(spans, s => s.GetTagItem("gen_ai.request.model") is not null);
        Assert.Equal("TaskGeneration", feature.GetTagItem("memeup.ai.feature"));
        Assert.Equal(feature.SpanId, span.ParentSpanId); // model attempts group under the feature span
        Assert.Equal("deepseek-chat", span.GetTagItem("gen_ai.request.model"));
        Assert.Equal(12, span.GetTagItem("gen_ai.usage.input_tokens"));
        Assert.DoesNotContain(span.Tags, t => t.Value?.Contains("secret learner text", StringComparison.Ordinal) == true);
    }
}
