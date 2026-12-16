using MemeUp.AI;

namespace MemeUp.Core.Ai;

/// <summary>One charged model call. Source for the daily budget and the AI Insights page.</summary>
public sealed class AiUsageEntry
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public DateTimeOffset OccurredAt { get; init; }
    public AiFeature Feature { get; init; }
    public string? Model { get; init; }
    public long InputTokens { get; init; }
    public long OutputTokens { get; init; }

    /// <summary>Null when the model has no configured price (tracked by tokens only).</summary>
    public decimal? CostUsd { get; init; }

    /// <summary>Prompt that produced the call (<c>id@version#hash</c>), when it came from prompts/.</summary>
    public string? PromptVersion { get; init; }
}
