using System.Collections.Concurrent;
using Microsoft.Extensions.Options;
using Polly;
using Polly.CircuitBreaker;
using Polly.Retry;
using Polly.Timeout;

namespace MemeUp.AI.Resilience;

/// <summary>
/// One pipeline per model target (provider + model), shared by every feature that uses it, so a failing
/// provider opens one circuit for all of them. Order, outer to inner: retry → circuit breaker → attempt timeout.
/// </summary>
public sealed class AiResiliencePipelines(IOptions<AiResilienceOptions> options, TimeProvider clock)
{
    private readonly ConcurrentDictionary<string, ResiliencePipeline> _pipelines = new(StringComparer.OrdinalIgnoreCase);

    public ResiliencePipeline For(string provider, string model) =>
        _pipelines.GetOrAdd($"{provider}/{model}", _ => Build(options.Value));

    private ResiliencePipeline Build(AiResilienceOptions o)
    {
        var builder = new ResiliencePipelineBuilder { TimeProvider = clock };

        if (o.MaxRetries > 0) // Polly requires at least one attempt; zero means "no retry strategy"
        {
            builder.AddRetry(new RetryStrategyOptions
            {
                MaxRetryAttempts = o.MaxRetries,
                BackoffType = DelayBackoffType.Exponential,
                UseJitter = true,
                Delay = o.RetryBaseDelay,
                ShouldHandle = new PredicateBuilder().Handle<Exception>(TransientAiErrors.IsTransient),
            });
        }

        return builder
            .AddCircuitBreaker(new CircuitBreakerStrategyOptions
            {
                FailureRatio = o.BreakFailureRatio,
                MinimumThroughput = o.BreakMinimumThroughput,
                SamplingDuration = o.BreakSamplingDuration,
                BreakDuration = o.BreakDuration,
                ShouldHandle = new PredicateBuilder().Handle<Exception>(TransientAiErrors.IsTransient),
            })
            .AddTimeout(new TimeoutStrategyOptions { Timeout = o.AttemptTimeout })
            .Build();
    }
}
