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
        ["AI:Budget:MaxOutputTokens"] = "3",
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

        var record = s.Usage.Records[^1];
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

    [Theory]
    [InlineData("InputPerMillion", "OutputPerMillion")]
    [InlineData("OutputPerMillion")]
    public async Task A_model_without_a_full_price_is_never_called(params string[] missing)
    {
        using var s = Build(c => Array.ForEach(missing, key => c.Remove($"AI:Pricing:Models:cheap-model:{key}")));

        var error = await Assert.ThrowsAsync<AiFeatureUnavailableException>(() => s.Client(AiFeature.Tutor).GetResponseAsync("Hallo?"));

        Assert.Equal(AiUnavailableReason.NotConfigured, error.Reason);
        Assert.Empty(s.Primary.Requests);
        Assert.Empty(s.Backup.Requests); // a refusal is not a provider failure: no failover
    }

    [Fact]
    public async Task A_fallback_without_a_price_is_never_called()
    {
        using var s = Build(c =>
        {
            c.Remove("AI:Pricing:Models:steady-model:InputPerMillion");
            c.Remove("AI:Pricing:Models:steady-model:OutputPerMillion");
        });
        s.Primary.Script = _ => HttpStatusCode.ServiceUnavailable;

        var error = await Assert.ThrowsAsync<AiFeatureUnavailableException>(() => s.Client(AiFeature.Tutor).GetResponseAsync("Hallo?"));

        Assert.Equal(AiUnavailableReason.NotConfigured, error.Reason);
        Assert.Empty(s.Backup.Requests);
    }

    [Fact]
    public async Task A_model_priced_at_zero_is_free_and_works()
    {
        using var s = Build(c =>
        {
            c["AI:Pricing:Models:cheap-model:InputPerMillion"] = "0";
            c["AI:Pricing:Models:cheap-model:OutputPerMillion"] = "0";
        });

        await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => s.Client(AiFeature.Tutor).GetResponseAsync("Hallo?")));

        Assert.Equal(5, s.Primary.Requests.Count);
        Assert.All(s.Usage.Records, r => Assert.Equal(0m, r.CostUsd));
    }

    [Fact]
    public async Task An_answer_under_another_model_name_is_charged_at_the_configured_price()
    {
        using var s = Build();
        s.Primary.AnswerModel = "cheap-model-2026-01-01";

        await s.Client(AiFeature.Tutor).GetResponseAsync("Hallo?");

        Assert.Equal(("cheap-model-2026-01-01", 0.018m), (s.Usage.Records[0].Model, s.Usage.Records[0].CostUsd));
    }

    [Fact]
    public async Task Parallel_calls_cannot_together_pass_the_cap()
    {
        using var s = Build();
        s.Primary.Delay = TimeSpan.FromSeconds(1);

        var calls = Enumerable.Range(0, 20).Select(_ => s.Client(AiFeature.Tutor).GetResponseAsync("Hallo?")).ToArray();
        await Assert.ThrowsAsync<AiFeatureUnavailableException>(() => Task.WhenAll(calls));

        Assert.Equal(8, s.Primary.Requests.Count); // 8 × 0.028 reserved fits the 0.25 cap, the 9th does not
        Assert.True(s.Usage.Records.Sum(r => r.CostUsd) <= 0.25m);

        await s.Client(AiFeature.Tutor).GetResponseAsync("Hallo?"); // reservations were replaced by the real cost
    }

    [Fact]
    public async Task Parallel_calls_of_different_features_share_the_total_cap()
    {
        using var s = Build(c => c["AI:Budget:DailyUsdTotal"] = "0.06");
        s.Primary.Delay = TimeSpan.FromSeconds(1);

        var calls = new[] { AiFeature.Tutor, AiFeature.AnswerGrading, AiFeature.Tutor, AiFeature.AnswerGrading }
            .Select(f => s.Client(f).GetResponseAsync("Hallo?")).ToArray();
        await Assert.ThrowsAsync<AiFeatureUnavailableException>(() => Task.WhenAll(calls));

        Assert.Equal(2, s.Primary.Requests.Count);
    }

    [Fact]
    public async Task A_cancelled_call_is_charged_the_upper_estimate()
    {
        using var s = Build();
        s.Primary.Delay = TimeSpan.FromSeconds(30);
        using var cancel = new CancellationTokenSource();

        var call = s.Client(AiFeature.Tutor).GetResponseAsync("Hallo?", cancellationToken: cancel.Token);
        await Sent(s.Primary);
        await cancel.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => call);

        // input: 6 bytes of text + 16 for the message; output: the 3-token limit
        Assert.Equal(("cheap-model", 0.028m), (Assert.Single(s.Usage.Records).Model, s.Usage.Records[0].CostUsd));
        Assert.Empty(s.Backup.Requests);
    }

    [Fact]
    public async Task Every_failed_attempt_that_may_be_billed_is_charged()
    {
        using var s = Build(c =>
        {
            c["AI:Resilience:MaxRetries"] = "2";
            c["AI:Resilience:RetryBaseDelay"] = "00:00:00.001";
            c["AI:Resilience:BreakMinimumThroughput"] = "100";
        });
        s.Primary.Script = _ => HttpStatusCode.InternalServerError;

        await s.Client(AiFeature.Tutor).GetResponseAsync("Hallo?");

        Assert.Equal([0.028m, 0.028m, 0.028m, 0.09m], s.Usage.Records.Select(r => r.CostUsd!.Value));
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    public async Task A_call_the_provider_rejects_is_not_charged(HttpStatusCode status)
    {
        using var s = Build();
        s.Primary.Script = _ => status;

        await s.Client(AiFeature.Tutor).GetResponseAsync("Hallo?");

        Assert.Equal("steady-model", Assert.Single(s.Usage.Records).Model);
    }

    [Fact]
    public async Task An_answer_without_token_counts_is_charged_the_upper_estimate()
    {
        using var s = Build();
        s.Primary.ReportUsage = false;

        await s.Client(AiFeature.Tutor).GetResponseAsync("Hallo?");

        Assert.Equal(0.028m, Assert.Single(s.Usage.Records).CostUsd);
    }

    [Fact]
    public async Task An_abandoned_stream_is_charged()
    {
        using var s = Build();

        await foreach (var _ in s.Client(AiFeature.Tutor).GetStreamingResponseAsync("Hallo?"))
        {
            break;
        }

        Assert.Equal(0.028m, Assert.Single(s.Usage.Records).CostUsd);
    }

    [Fact]
    public async Task A_call_without_an_output_limit_gets_one()
    {
        using var s = Build(c => c["AI:Budget:MaxOutputTokens"] = "700");

        await s.Client(AiFeature.Tutor).GetResponseAsync("Hallo?");

        Assert.Equal(700, s.Primary.Requests[0].Body["max_completion_tokens"]!.GetValue<int>());
    }

#pragma warning disable MEAI001 // IImageGenerator is experimental
    [Fact]
    public async Task An_image_model_without_a_price_is_never_called()
    {
        using var s = Build(c => c.Remove("AI:Pricing:Models:image-model:PerImage"));
        var images = s.Host.Services.GetRequiredKeyedService<IImageGenerator>(AiFeature.Illustration);

        var error = await Assert.ThrowsAsync<AiFeatureUnavailableException>(() => images.GenerateAsync(new ImageGenerationRequest("x")));

        Assert.Equal(AiUnavailableReason.NotConfigured, error.Reason);
        Assert.Empty(s.Primary.Requests);
    }

    [Fact]
    public async Task A_cancelled_image_call_is_charged()
    {
        using var s = Build();
        s.Primary.Delay = TimeSpan.FromSeconds(30);
        var images = s.Host.Services.GetRequiredKeyedService<IImageGenerator>(AiFeature.Illustration);
        using var cancel = new CancellationTokenSource();

        var call = images.GenerateAsync(new ImageGenerationRequest("x"), cancellationToken: cancel.Token);
        await Sent(s.Primary);
        await cancel.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => call);

        Assert.Equal(0.04m, Assert.Single(s.Usage.Records).CostUsd);
    }
#pragma warning restore MEAI001

    private static async Task Sent(FakeProviderHandler provider)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        while (provider.Requests.Count == 0)
        {
            await Task.Delay(10, timeout.Token);
        }
    }
}
