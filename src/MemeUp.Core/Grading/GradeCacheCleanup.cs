using MemeUp.Core.Persistence;
using Microsoft.EntityFrameworkCore;

namespace MemeUp.Core.Grading;

/// <summary>Deletes cached grades older than <see cref="GradeCacheEntry.Lifetime"/>.</summary>
public sealed class GradeCacheCleanup(MemeUpDbContext db, TimeProvider clock)
{
    /// <summary>One DELETE statement, so repeated or simultaneous runs are safe. Returns the number of deleted rows.</summary>
    public Task<int> DeleteExpiredAsync(CancellationToken ct)
    {
        var expiredAt = clock.GetUtcNow() - GradeCacheEntry.Lifetime;
        return db.GradeCache.Where(e => e.CreatedAt <= expiredAt).ExecuteDeleteAsync(ct);
    }
}
