using System.Diagnostics;
using System.Net;
using MemeUp.AI.Routing;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace MemeUp.AI.Tests;

public sealed class ResilienceTests
{
    private static readonly Dictionary<string, string?> PrimaryWithFallback = new()
    {
        ["AI:Providers:primary:Endpoint"] = "https://primary.example/v1",
        ["AI:Providers:backup:Endpoint"] = "https://backup.example/v1",
        ["AI:Features:Tutor:Provider"] = "primary",
        ["AI:Features:Tutor:Model"] = "cheap-model",
        ["AI:Features:Tutor:Fallback:Provider"] = "backup",
        ["AI:Features:Tutor:Fallback:Model"] = "steady-model",
        ["AI:Pricing:Models:cheap-model:InputPerMillion"] = "0",
        ["AI:Pricing:Models:cheap-model:OutputPerMillion"] = "0",
        ["AI:Pricing:Models:steady-model:InputPerMillion"] = "0",
        ["AI:Pricing:Models:steady-model:OutputPerMillion"] = "0",
        ["AI:Resilience:MaxRetries"] = "2",
        ["AI:Resilience:RetryBaseDelay"] = "00:00:00.001",
        ["AI:Resilience:AttemptTimeout"] = "00:00:00.300",
        ["AI:Resilience:BreakMinimumThroughput"] = "100", // keep the breaker out of the way unless a test lowers it
    };

    private sealed record Setup(IHost Host, FakeProviderHandler Primary, FakeProviderHandler Backup) : IDisposable
    {
        public IChatClient Tutor => Host.Services.GetRequiredKeyedService<IChatClient>(AiFeature.Tutor);

        public void Dispose() => Host.Dispose();
    }

    private static Setup Build(Action<Dictionary<string, string?>>? tweak = null)
    {
        var settings = new Dictionary<string, string?>(PrimaryWithFallback);
        tweak?.Invoke(settings);

        var builder = Host.CreateApplicationBuilder();
        builder.Configuration.Sources.Clear();
        builder.Configuration.AddInMemoryCollection(settings);
        builder.AddMemeUpAI();

        var primary = new FakeProviderHandler("from primary");
        var backup = new FakeProviderHandler("from backup");
        builder.Services.AddHttpClient(AiRegistration.HttpClientName("primary")).ConfigurePrimaryHttpMessageHandler(() => primary);
        builder.Services.AddHttpClient(AiRegistration.HttpClientName("backup")).ConfigurePrimaryHttpMessageHandler(() => backup);
        return new Setup(builder.Build(), primary, backup);
    }

    [Fact]
    public async Task A_transient_error_is_retried_on_the_same_model()
    {
        using var s = Build();
        s.Primary.Script = i => i == 0 ? HttpStatusCode.ServiceUnavailable : null;

        var reply = await s.Tutor.GetResponseAsync("Hallo?");

        Assert.Equal("from primary", reply.Text);
        Assert.Equal(2, s.Primary.Requests.Count);
        Assert.Empty(s.Backup.Requests);
    }

    [Fact]
    public async Task A_rate_limited_primary_fails_over_after_its_retries()
    {
        using var s = Build();
        s.Primary.Script = _ => HttpStatusCode.TooManyRequests;

        var reply = await s.Tutor.GetResponseAsync("Hallo?");

        Assert.Equal("from backup", reply.Text);
        Assert.Equal(3, s.Primary.Requests.Count); // first try + 2 retries
        Assert.Single(s.Backup.Requests);
    }

    [Fact]
    public async Task Non_transient_errors_are_not_retried_but_still_fail_over()
    {
        using var s = Build();
        s.Primary.Script = _ => HttpStatusCode.Unauthorized; // e.g. a revoked key: retrying cannot help

        var reply = await s.Tutor.GetResponseAsync("Hallo?");

        Assert.Single(s.Primary.Requests);
        Assert.Equal("from backup", reply.Text);
    }

    [Fact]
    public async Task A_slow_model_times_out_per_attempt()
    {
        using var s = Build(c => c["AI:Resilience:MaxRetries"] = "0");
        s.Primary.Delay = TimeSpan.FromSeconds(5);

        var timer = Stopwatch.StartNew();
        var reply = await s.Tutor.GetResponseAsync("Hallo?");

        Assert.Equal("from backup", reply.Text);
        Assert.True(timer.Elapsed < TimeSpan.FromSeconds(3), $"took {timer.Elapsed}");
    }

    [Fact]
    public async Task An_open_circuit_skips_the_failing_provider_without_calling_it()
    {
        using var s = Build(c =>
        {
            c["AI:Resilience:MaxRetries"] = "0";
            c["AI:Resilience:BreakMinimumThroughput"] = "2";
            c["AI:Resilience:BreakDuration"] = "00:05:00";
        });
        s.Primary.Script = _ => HttpStatusCode.BadGateway;

        for (var i = 0; i < 2; i++)
        {
            await s.Tutor.GetResponseAsync("Hallo?"); // two failures open the circuit
        }

        var callsBefore = s.Primary.Requests.Count;
        var reply = await s.Tutor.GetResponseAsync("Hallo?");

        Assert.Equal("from backup", reply.Text);
        Assert.Equal(callsBefore, s.Primary.Requests.Count);
    }

    [Fact]
    public async Task Caller_cancellation_does_not_fail_over()
    {
        using var s = Build();
        s.Primary.Delay = TimeSpan.FromSeconds(5);
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(50));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => s.Tutor.GetResponseAsync("Hallo?", cancellationToken: cts.Token));
        Assert.Empty(s.Backup.Requests);
    }

    [Fact]
    public async Task Streaming_fails_over_before_the_first_token()
    {
        using var s = Build(c => c["AI:Resilience:MaxRetries"] = "0");
        s.Primary.Script = _ => HttpStatusCode.InternalServerError;

        var text = string.Concat(await s.Tutor.GetStreamingResponseAsync("Hallo?").Select(u => u.Text).ToListAsync());

        Assert.Equal("from backup", text);
    }

    [Fact]
    public async Task Failover_is_visible_in_the_trace()
    {
        using var collector = new SpanCollector();
        using var s = Build(c => c["AI:Resilience:MaxRetries"] = "0");
        s.Primary.Script = _ => HttpStatusCode.ServiceUnavailable;

        await s.Tutor.GetResponseAsync("Hallo?");
        var spans = collector.Spans;

        var feature = Assert.Single(spans, a => a.GetTagItem("memeup.ai.feature") is not null);
        Assert.Equal(true, feature.GetTagItem("memeup.ai.fallback_used"));
        Assert.Contains(feature.Events, e => e.Name == "memeup.ai.failover");
        Assert.Equal(["cheap-model", "steady-model"], spans.Select(a => a.GetTagItem("gen_ai.request.model")).OfType<string>().Order());
    }
}
