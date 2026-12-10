namespace MemeUp.Core.Progress;

/// <summary>Append-only record of every submitted attempt, kept for analytics and recommendations.</summary>
public sealed class AttemptLog
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid LearnerId { get; init; }
    public Guid LevelId { get; init; }
    public Guid TaskId { get; init; }
    public int AttemptNumber { get; init; }
    public AttemptOutcome Outcome { get; init; }
    public int PointsAwarded { get; init; }
    public int TimeSpentSec { get; init; }
    public DateTimeOffset StartedAt { get; init; }
    public DateTimeOffset SubmittedAt { get; init; }
    public string? ClientAgent { get; init; }
    public string? ClientTimeZone { get; init; }
}
