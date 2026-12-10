namespace MemeUp.Core.Progress;

/// <summary>A Learner's state for one Task within the current Level run.</summary>
public sealed class TaskProgress : ITimestamped
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid LearnerId { get; init; }
    public Guid LevelId { get; init; }
    public Guid TaskId { get; init; }
    public int AttemptsUsed { get; set; }
    public int PointsEarned { get; set; }
    public bool IsCompleted { get; set; }
    public int TimeSpentSec { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public uint Version { get; set; }
}
