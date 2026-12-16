using MemeUp.Core.Persistence;
using Microsoft.EntityFrameworkCore;

namespace MemeUp.Core.Memes.Pipeline;

/// <summary>
/// Hands out Pipeline Runs from a work queue kept in PostgreSQL next to the data it works on (no extra broker to run).
/// Workers claim runs with <c>FOR UPDATE SKIP LOCKED</c>, so any number of them can poll without ever taking the
/// same run, and a crashed worker's run goes back to the queue.
/// </summary>
public sealed class PipelineDispatcher(MemeUpDbContext db, TimeProvider clock)
{
    public const int MaxAttempts = 3;
    public static readonly TimeSpan StaleAfter = TimeSpan.FromMinutes(10);
    private const string GaveUp = "Gave up after repeated worker interruptions.";

    /// <summary>Claims the oldest queued run, or returns null when the queue is empty.</summary>
    public async Task<PipelineRun?> ClaimNextAsync(CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var claimed = await db.Database.SqlQuery<Guid>($"""
            UPDATE "PipelineRuns"
               SET "Status" = 'Running', "StartedAt" = {now}, "Attempts" = "Attempts" + 1
             WHERE "Id" = (SELECT "Id" FROM "PipelineRuns"
                            WHERE "Status" = 'Queued'
                            ORDER BY "CreatedAt"
                            FOR UPDATE SKIP LOCKED
                            LIMIT 1)
            RETURNING "Id" AS "Value"
            """).ToListAsync(ct);

        return claimed.Count == 0 ? null : await db.PipelineRuns.SingleAsync(r => r.Id == claimed[0], ct);
    }

    /// <summary>
    /// Runs stuck in Running (worker crashed or was redeployed mid-run) go back to the queue, or fail after
    /// <see cref="MaxAttempts"/>. Returns how many were recovered.
    /// </summary>
    public async Task<int> RecoverStaleAsync(CancellationToken ct)
    {
        var cutoff = clock.GetUtcNow() - StaleAfter;
        var requeued = await db.PipelineRuns
            .Where(r => r.Status == PipelineRunStatus.Running && r.StartedAt < cutoff && r.Attempts < MaxAttempts)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.Status, PipelineRunStatus.Queued), ct);

        var failed = await db.PipelineRuns
            .Where(r => r.Status == PipelineRunStatus.Running && r.StartedAt < cutoff && r.Attempts >= MaxAttempts)
            .ExecuteUpdateAsync(s => s
                .SetProperty(r => r.Status, PipelineRunStatus.Failed)
                .SetProperty(r => r.FinishedAt, clock.GetUtcNow())
                .SetProperty(r => r.Error, GaveUp), ct);

        if (failed > 0)
        {
            await db.Memes
                .Where(m => m.Status == MemeStatus.Processing
                    && db.PipelineRuns.Any(r => r.MemeId == m.Id && r.Status == PipelineRunStatus.Failed && r.Error == GaveUp))
                .ExecuteUpdateAsync(s => s.SetProperty(m => m.Status, MemeStatus.Failed), ct);
        }

        return requeued + failed;
    }
}
