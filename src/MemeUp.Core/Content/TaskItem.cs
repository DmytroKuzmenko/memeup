namespace MemeUp.Core.Content;

/// <summary>
/// A Task (see CONTEXT.md). Named TaskItem to avoid clashing with <see cref="System.Threading.Tasks.Task"/>.
/// </summary>
public sealed class TaskItem : ITimestamped, IOrdered
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid LevelId { get; set; }
    public Level? Level { get; set; }
    public TaskType Type { get; set; } = TaskType.TextChoice;
    public string? HeaderText { get; set; }
    public string? ImageUrl { get; set; }

    /// <summary>Attribution link to the Meme Source of the image.</summary>
    public string? ImageSourceUrl { get; set; }

    /// <summary>Free-Answer Tasks: what a good answer does, for the grader. Never sent to Learners before they answer.</summary>
    public string? Rubric { get; set; }

    /// <summary>Free-Answer Tasks: one good answer, shown once the Task is settled.</summary>
    public string? ReferenceAnswer { get; set; }

    /// <summary>The explanation shown after answering; for Pipeline Tasks the English one.</summary>
    public string? ExplanationText { get; set; }

    /// <summary>The explanation per Explanation Language ("en", "uk", "de"), when the Pipeline wrote them all.</summary>
    public Dictionary<string, string>? ExplanationTranslations { get; set; }

    /// <summary>The explanation in the Learner's Explanation Language, falling back to <see cref="ExplanationText"/>.</summary>
    public string? ExplanationFor(ExplanationLanguage language) =>
        language != ExplanationLanguage.En
        && ExplanationTranslations?.GetValueOrDefault(language.ToString().ToLowerInvariant()) is { Length: > 0 } text
            ? text
            : ExplanationText; // English is the source text; a missing translation falls back to it.

    /// <summary>The Meme this Task was made from, when it came through the Pipeline (the Tutor uses its Meme Card).</summary>
    public Guid? MemeId { get; set; }
    public int OrderIndex { get; set; }
    public int? TimeLimitSec { get; set; }

    /// <summary>Points for a correct answer on attempt 1, 2 and 3. Zero disables that attempt.</summary>
    public int PointsAttempt1 { get; set; }
    public int PointsAttempt2 { get; set; }
    public int PointsAttempt3 { get; set; }

    public PublishStatus Status { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    /// <summary>Optimistic concurrency token (PostgreSQL xmin); Curator edits must send the version they read.</summary>
    public uint Version { get; set; }

    public List<TaskOption> Options { get; } = [];
}
