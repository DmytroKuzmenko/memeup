namespace MemeUp.Core.Progress;

public enum LevelStatus
{
    NotStarted = 0,
    InProgress = 1,
    Completed = 2,

    /// <summary>Computed from earlier Levels (see <see cref="Rules.LevelLocking"/>); never stored.</summary>
    Locked = 3,
}
