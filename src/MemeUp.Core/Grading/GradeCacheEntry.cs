namespace MemeUp.Core.Grading;

/// <summary>
/// Exact-match cache for Free-Answer grading (ADR-0006). The key is a hash: the Learner's text itself is not stored.
/// It covers the Task's rubric, the prompt version and the feedback language, so changing any of them misses.
/// </summary>
public sealed class GradeCacheEntry
{
    /// <summary>
    /// Feedback and correction can repeat a Learner's words, and a row has no link to a Learner, so it cannot be deleted
    /// with an Account. Instead every row expires this long after it was created, however often it is used.
    /// </summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromDays(90);

    /// <summary>SHA-256 hex of task, rubric, prompt version, language and the normalised answer.</summary>
    public required string Key { get; init; }
    public Guid TaskId { get; init; }
    public int Score { get; init; }
    public required string Feedback { get; init; }
    public string? Correction { get; init; }
    public required string PromptVersion { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public int Hits { get; set; }
}
