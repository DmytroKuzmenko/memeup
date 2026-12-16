using MemeUp.Core.Content;
using MemeUp.Core.Persistence;
using Microsoft.EntityFrameworkCore;

namespace MemeUp.Api.Features.Curator;

internal static class CuratorPersistence
{
    /// <summary>
    /// Makes the save fail unless the row still has the version the Curator loaded. The entity is marked modified
    /// so the UPDATE (and its version check) runs even when the edit happens to change nothing; otherwise an unchanged
    /// edit would leave the version as it was and a stale edit after it would slip through.
    /// </summary>
    public static void ExpectVersion<T>(this MemeUpDbContext db, T entity, uint version)
        where T : class
    {
        var entry = db.Entry(entity);
        entry.Property<uint>("Version").OriginalValue = version;
        if (entry.State == EntityState.Unchanged)
        {
            entry.State = EntityState.Modified;
        }
    }

    /// <returns>False when another edit won (optimistic concurrency).</returns>
    public static async Task<bool> TrySaveAsync(this MemeUpDbContext db, CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            return false;
        }
    }

    /// <summary>Applies a complete new order. Returns false if the ids are not exactly the siblings.</summary>
    public static bool ApplyOrder<T>(IReadOnlyList<T> siblings, IReadOnlyList<Guid> ids)
        where T : IOrdered
    {
        if (ids.Count != siblings.Count || ids.Distinct().Count() != ids.Count || !siblings.All(s => ids.Contains(s.Id)))
        {
            return false;
        }

        var position = ids.Select((id, i) => (id, i)).ToDictionary(x => x.id, x => x.i);
        foreach (var sibling in siblings)
        {
            sibling.OrderIndex = position[sibling.Id];
        }

        return true;
    }

    public static int NextOrderIndex(IEnumerable<IOrdered> siblings) =>
        siblings.Select(s => s.OrderIndex).DefaultIfEmpty(-1).Max() + 1;
}
