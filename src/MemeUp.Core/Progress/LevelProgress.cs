namespace MemeUp.Core.Progress;

/// <summary>A Learner's state in one Level across runs.</summary>
public sealed class LevelProgress : ITimestamped
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid LearnerId { get; init; }
    public Guid LevelId { get; init; }
    public LevelStatus Status { get; set; } = LevelStatus.NotStarted;

    /// <summary>Score of the current (or most recent) run.</summary>
    public int RunScore { get; set; }

    public int BestScore { get; set; }
    public int MaxScore { get; set; }
    public int RunsCount { get; set; }
    public DateTimeOffset? LastCompletedAt { get; set; }
    public DateTimeOffset? ReplayAvailableAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    /// <summary>Optimistic concurrency token (PostgreSQL xmin).</summary>
    public uint Version { get; set; }
}
