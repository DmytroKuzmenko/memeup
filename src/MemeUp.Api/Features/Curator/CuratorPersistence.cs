using MemeUp.Core.Content;
using MemeUp.Core.Persistence;
using Microsoft.EntityFrameworkCore;

namespace MemeUp.Api.Features.Curator;

internal static class CuratorPersistence
{
    /// <summary>
    /// Optimistic concurrency for Curator edits. Returns false when the row has moved on since the Curator loaded it
    /// (a stale edit). Otherwise marks the entity modified, so the UPDATE and its <c>WHERE xmin = …</c> check run even
    /// when the edit changes nothing; that check catches a competing save between this load and the save.
    /// </summary>
    /// <remarks>
    /// The stale case is decided here rather than by writing the old version into the original value: EF then treats
    /// the entity as already modified and updates only the changed columns, and the check became unreliable (#92).
    /// </remarks>
    public static bool ExpectVersion<T>(this MemeUpDbContext db, T entity, uint version)
        where T : class
    {
        var entry = db.Entry(entity);
        if (entry.Property<uint>("Version").CurrentValue != version)
        {
            return false;
        }

        if (entry.State == EntityState.Unchanged)
        {
            entry.State = EntityState.Modified;
        }

        return true;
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
