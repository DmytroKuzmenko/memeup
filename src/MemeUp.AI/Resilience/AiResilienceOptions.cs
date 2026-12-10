namespace MemeUp.AI.Resilience;

/// <summary><c>AI:Resilience</c>. Defaults suit chat completions from hosted LLM APIs.</summary>
public sealed class AiResilienceOptions
{
    public const string SectionName = "AI:Resilience";

    /// <summary>One model call; long generations can legitimately take tens of seconds.</summary>
    public TimeSpan AttemptTimeout { get; set; } = TimeSpan.FromSeconds(60);

    /// <summary>Retries of the same target on transient errors (429, 5xx, timeouts) before failing over.</summary>
    public int MaxRetries { get; set; } = 2;

    public TimeSpan RetryBaseDelay { get; set; } = TimeSpan.FromSeconds(1);

    /// <summary>Open the circuit for a target when this share of calls fails within the sampling window.</summary>
    public double BreakFailureRatio { get; set; } = 0.5;

    public int BreakMinimumThroughput { get; set; } = 4;

    public TimeSpan BreakSamplingDuration { get; set; } = TimeSpan.FromSeconds(60);

    public TimeSpan BreakDuration { get; set; } = TimeSpan.FromSeconds(30);
}
