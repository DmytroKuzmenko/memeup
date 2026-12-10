namespace MemeUp.Core.Progress;

/// <summary>
/// One delivered attempt at a Task. The Learner submits against its <see cref="Token"/>,
/// which makes each attempt single-use and lets the server own the timer.
/// </summary>
public sealed class TaskAttempt
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid Token { get; init; } = Guid.NewGuid();
    public Guid LearnerId { get; init; }
    public Guid LevelId { get; init; }
    public Guid TaskId { get; init; }
    public int AttemptNumber { get; init; }
    public DateTimeOffset StartedAt { get; init; }

    /// <summary>Deadline including grace period; null when the Task has no time limit.</summary>
    public DateTimeOffset? ExpiresAt { get; set; }

    public bool IsFinalized { get; set; }
    public uint Version { get; set; }

    public bool IsExpiredAt(DateTimeOffset now) => ExpiresAt is { } deadline && now > deadline;
}
