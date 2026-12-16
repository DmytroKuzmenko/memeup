using System.Collections.Concurrent;

namespace MemeUp.AI.Budget;

/// <summary>One completed model call, as charged against the budget.</summary>
public sealed record AiUsageRecord(
    DateTimeOffset OccurredAt, AiFeature Feature, string? Model, long InputTokens, long OutputTokens, decimal? CostUsd,
    string? PromptVersion = null);

/// <summary>Where spending is recorded. The application stores it in PostgreSQL; tests use memory.</summary>
public interface IAiUsageStore
{
    Task RecordAsync(AiUsageRecord usage, CancellationToken ct);

    /// <summary>Spend since <paramref name="since"/>, for one feature or (null) all features.</summary>
    Task<decimal> SpentSinceAsync(DateTimeOffset since, AiFeature? feature, CancellationToken ct);
}

public sealed class InMemoryAiUsageStore : IAiUsageStore
{
    private readonly ConcurrentQueue<AiUsageRecord> _records = new();

    public IReadOnlyList<AiUsageRecord> Records => [.. _records];

    public Task RecordAsync(AiUsageRecord usage, CancellationToken ct)
    {
        _records.Enqueue(usage);
        return Task.CompletedTask;
    }

    public Task<decimal> SpentSinceAsync(DateTimeOffset since, AiFeature? feature, CancellationToken ct) =>
        Task.FromResult(_records
            .Where(r => r.OccurredAt >= since && (feature is null || r.Feature == feature))
            .Sum(r => r.CostUsd ?? 0));
}
