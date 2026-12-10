using MemeUp.Core.Progress;

namespace MemeUp.Core.Rules;

public readonly record struct LevelLockInput(Guid LevelId, int OrderIndex, LevelStatus StoredStatus);

/// <summary>
/// Levels in a Theme unlock in order: every completed Level stays completed,
/// the first not-completed Level is open, and every Level after it is locked.
/// </summary>
public static class LevelLocking
{
    public static IReadOnlyDictionary<Guid, LevelStatus> Compute(IEnumerable<LevelLockInput> levels)
    {
        ArgumentNullException.ThrowIfNull(levels);

        var result = new Dictionary<Guid, LevelStatus>();
        var openLevelAssigned = false;

        foreach (var level in levels.OrderBy(l => l.OrderIndex).ThenBy(l => l.LevelId))
        {
            if (level.StoredStatus == LevelStatus.Completed)
            {
                result[level.LevelId] = LevelStatus.Completed;
            }
            else if (!openLevelAssigned)
            {
                result[level.LevelId] = level.StoredStatus == LevelStatus.InProgress
                    ? LevelStatus.InProgress
                    : LevelStatus.NotStarted;
                openLevelAssigned = true;
            }
            else
            {
                result[level.LevelId] = LevelStatus.Locked;
            }
        }

        return result;
    }
}
