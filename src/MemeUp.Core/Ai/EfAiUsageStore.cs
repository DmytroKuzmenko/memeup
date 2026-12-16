using MemeUp.AI;
using MemeUp.AI.Budget;
using MemeUp.Core.Persistence;
using Microsoft.EntityFrameworkCore;

namespace MemeUp.Core.Ai;

internal sealed class EfAiUsageStore(MemeUpDbContext db) : IAiUsageStore
{
    public async Task RecordAsync(AiUsageRecord usage, CancellationToken ct)
    {
        db.AiUsage.Add(new AiUsageEntry
        {
            OccurredAt = usage.OccurredAt,
            Feature = usage.Feature,
            Model = usage.Model,
            InputTokens = usage.InputTokens,
            OutputTokens = usage.OutputTokens,
            CostUsd = usage.CostUsd,
            PromptVersion = usage.PromptVersion,
        });
        await db.SaveChangesAsync(ct);
    }

    public async Task<decimal> SpentSinceAsync(DateTimeOffset since, AiFeature? feature, CancellationToken ct) =>
        await db.AiUsage.AsNoTracking()
            .Where(u => u.OccurredAt >= since && (feature == null || u.Feature == feature))
            .SumAsync(u => u.CostUsd ?? 0, ct);
}
