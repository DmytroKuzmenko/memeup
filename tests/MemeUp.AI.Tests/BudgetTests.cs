using System.Net;
using MemeUp.AI.Budget;
using MemeUp.AI.Routing;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace MemeUp.AI.Tests;

public sealed class BudgetTests
{
    private static readonly Dictionary<string, string?> Base = new()
    {
        ["AI:Providers:primary:Endpoint"] = "https://primary.example/v1",
        ["AI:Providers:backup:Endpoint"] = "https://backup.example/v1",
        ["AI:Features:Tutor:Provider"] = "primary",
        ["AI:Features:Tutor:Model"] = "cheap-model",
        ["AI:Features:Tutor:Fallback:Provider"] = "backup",
        ["AI:Features:Tutor:Fallback:Model"] = "steady-model",
        ["AI:Features:AnswerGrading:Provider"] = "primary",
        ["AI:Features:AnswerGrading:Model"] = "cheap-model",
        ["AI:Features:Illustration:Provider"] = "primary",
        ["AI:Features:Illustration:Model"] = "image-model",
        ["AI:Pricing:Models:image-model:PerImage"] = "0.04",
        ["AI:Resilience:MaxRetries"] = "0",
        // The fake provider reports 12 input + 3 output tokens per call.
        ["AI:Pricing:Models:cheap-model:InputPerMillion"] = "1000",
        ["AI:Pricing:Models:cheap-model:OutputPerMillion"] = "2000",
        ["AI:Pricing:Models:steady-model:InputPerMillion"] = "5000",
        ["AI:Pricing:Models:steady-model:OutputPerMillion"] = "10000",
    };

    private sealed record Setup(IHost Host, FakeProviderHandler Primary, FakeProviderHandler Backup, InMemoryAiUsageStore Usage) : IDisposable
    {
        public IChatClient Client(AiFeature feature) => Host.Services.GetRequiredKeyedService<IChatClient>(feature);

        public void Dispose() => Host.Dispose();
    }

    private static Setup Build(Action<Dictionary<string, string?>>? tweak = null)
    {
        var settings = new Dictionary<string, string?>(Base);
        tweak?.Invoke(settings);
        var builder = Host.CreateApplicationBuilder();
        builder.Configuration.Sources.Clear();
        builder.Configuration.AddInMemoryCollection(settings);
        var usage = new InMemoryAiUsageStore();
        builder.Services.AddSingleton<IAiUsageStore>(usage);
        builder.AddMemeUpAI();

        var primary = new FakeProviderHandler("from primary");
        var backup = new FakeProviderHandler("from backup");
        builder.Services.AddHttpClient(AiRegistration.HttpClientName("primary")).ConfigurePrimaryHttpMessageHandler(() => primary);
        builder.Services.AddHttpClient(AiRegistration.HttpClientName("backup")).ConfigurePrimaryHttpMessageHandler(() => backup);
        return new Setup(builder.Build(), primary, backup, usage);
    }

#pragma warning disable MEAI001 // IImageGenerator is experimental
    [Fact]
    public async Task Images_are_charged_per_image_and_count_against_the_budget()
    {
        using var s = Build(c => c["AI:Budget:DailyUsd:Illustration"] = "0.04");
        var images = s.Host.Services.GetRequiredKeyedService<IImageGenerator>(AiFeature.Illustration);
        var request = new ImageGenerationRequest("a commuter on an empty platform");
        var options = new ImageGenerationOptions { ResponseFormat = ImageGenerationResponseFormat.Data };

        var response = await images.GenerateAsync(request, options);
        var refused = await Assert.ThrowsAsync<AiFeatureUnavailableException>(() => images.GenerateAsync(request, options));

        Assert.Equal(FakeProviderHandler.TinyPng, Assert.IsType<DataContent>(Assert.Single(response.Contents)).Data.ToArray());
        Assert.Equal((AiFeature.Illustration, "image-model", 0.04m), (s.Usage.Records[0].Feature, s.Usage.Records[0].Model, s.Usage.Records[0].CostUsd));
        Assert.Equal(AiUnavailableReason.BudgetExhausted, refused.Reason);
        Assert.Single(s.Primary.Requests); // the refused call never reached the provider
        Assert.EndsWith("/images/generations", s.Primary.Requests[0].Uri.AbsolutePath, StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_unconfigured_image_feature_fails_only_when_used()
    {
        using var s = Build(c =>
        {
            c.Remove("AI:Features:Illustration:Provider");
            c.Remove("AI:Features:Illustration:Model");
        });
        var images = s.Host.Services.GetRequiredKeyedService<IImageGenerator>(AiFeature.Illustration);

        var error = await Assert.ThrowsAsync<AiFeatureUnavailableException>(() => images.GenerateAsync(new ImageGenerationRequest("x")));

        Assert.Equal(AiUnavailableReason.NotConfigured, error.Reason);
    }
#pragma warning restore MEAI001

    [Fact]
    public async Task Each_call_is_charged_at_the_answering_models_price()
    {
        using var s = Build();

        await s.Client(AiFeature.Tutor).GetResponseAsync("Hallo?");

        var record = Assert.Single(s.Usage.Records);
        Assert.Equal((AiFeature.Tutor, "cheap-model", 12L, 3L), (record.Feature, record.Model, record.InputTokens, record.OutputTokens));
        Assert.Equal(0.018m, record.CostUsd); // (12 × 1000 + 3 × 2000) / 1M
    }

    [Fact]
    public async Task A_fallback_answer_is_charged_as_the_fallback_model()
    {
        using var s = Build();
        s.Primary.Script = _ => HttpStatusCode.ServiceUnavailable;

        await s.Client(AiFeature.Tutor).GetResponseAsync("Hallo?");

        var record = Assert.Single(s.Usage.Records);
        Assert.Equal(("steady-model", 0.09m), (record.Model, record.CostUsd));
    }

    [Fact]
    public async Task The_kill_switch_stops_calls_before_any_provider_is_contacted()
    {
        using var s = Build(c => c["AI:Budget:Enabled"] = "false");

        var error = await Assert.ThrowsAsync<AiFeatureUnavailableException>(() => s.Client(AiFeature.Tutor).GetResponseAsync("Hallo?"));

        Assert.Equal(AiUnavailableReason.Disabled, error.Reason);
        Assert.Empty(s.Primary.Requests);
    }

    [Fact]
    public async Task A_spent_feature_budget_refuses_that_feature_only()
    {
        using var s = Build(c => c["AI:Budget:DailyUsd:Tutor"] = "0.03");

        await s.Client(AiFeature.Tutor).GetResponseAsync("1"); // 0.018
        await s.Client(AiFeature.Tutor).GetResponseAsync("2"); // 0.036 ≥ 0.03
        var refused = await Assert.ThrowsAsync<AiFeatureUnavailableException>(() => s.Client(AiFeature.Tutor).GetResponseAsync("3"));
        var other = await s.Client(AiFeature.AnswerGrading).GetResponseAsync("grade");

        Assert.Equal(AiUnavailableReason.BudgetExhausted, refused.Reason);
        Assert.Equal(3, s.Primary.Requests.Count); // two Tutor calls and the grading call; the refused one never left
        Assert.Equal("from primary", other.Text);
    }

    [Fact]
    public async Task The_total_budget_caps_all_features_together()
    {
        using var s = Build(c => c["AI:Budget:DailyUsdTotal"] = "0.02");

        await s.Client(AiFeature.Tutor).GetResponseAsync("1"); // 0.018
        await s.Client(AiFeature.AnswerGrading).GetResponseAsync("2"); // 0.036 total
        var error = await Assert.ThrowsAsync<AiFeatureUnavailableException>(() => s.Client(AiFeature.Tutor).GetResponseAsync("3"));

        Assert.Equal(AiUnavailableReason.BudgetExhausted, error.Reason);
        Assert.Equal(2, s.Primary.Requests.Count);
    }

    [Fact]
    public async Task Models_without_a_price_are_tracked_by_tokens()
    {
        using var unpriced = Build(c =>
        {
            c.Remove("AI:Pricing:Models:cheap-model:InputPerMillion");
            c.Remove("AI:Pricing:Models:cheap-model:OutputPerMillion");
        });

        await unpriced.Client(AiFeature.Tutor).GetResponseAsync("Hallo?");

        var record = Assert.Single(unpriced.Usage.Records);
        Assert.Null(record.CostUsd);
        Assert.Equal(15, record.InputTokens + record.OutputTokens);
    }
}
