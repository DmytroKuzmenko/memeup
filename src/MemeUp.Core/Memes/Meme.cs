namespace MemeUp.Core.Memes;

public enum MemeStatus
{
    /// <summary>Waiting for (or in) a Pipeline Run.</summary>
    Processing = 0,

    /// <summary>The Pipeline produced a Meme Card; a Curator decides next (Review Queue).</summary>
    ReadyForReview = 1,

    Approved = 2,

    /// <summary>Rejected by a Curator, or automatically by moderation.</summary>
    Rejected = 3,

    /// <summary>The last Pipeline Run failed; a Curator can retry it.</summary>
    Failed = 4,

    /// <summary>Taken down for good after a Takedown Request; its stored images are deleted.</summary>
    Removed = 5,
}

/// <summary>A real piece of humour submitted for teaching, and everything the Pipeline learned about it (CONTEXT.md).</summary>
public sealed class Meme : ITimestamped
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public MemeStatus Status { get; set; } = MemeStatus.Processing;

    /// <summary>Where the Meme was found (page or image URL). Shown as attribution.</summary>
    public string? SourceUrl { get; set; }

    /// <summary>Free-text attribution, e.g. "Loriot, Das Frühstücksei (1978)".</summary>
    public string? Attribution { get; set; }

    /// <summary>The stored image (<c>/media/…</c>) learners see: the Enhanced Copy once the Pipeline made one.</summary>
    public string? ImageUrl { get; set; }

    /// <summary>The image as it was fetched or uploaded, kept so a Curator can compare (ADR-0003).</summary>
    public string? OriginalImageUrl { get; set; }

    /// <summary>A neutral generated picture with the caption, for when the original cannot be used (ADR-0003).</summary>
    public string? FallbackImageUrl { get; set; }

    /// <summary>The Curator's choice: learners see <see cref="FallbackImageUrl"/> instead of <see cref="ImageUrl"/>.</summary>
    public bool UseFallbackIllustration { get; set; }

    /// <summary>The image learners see.</summary>
    public string? DisplayImageUrl => UseFallbackIllustration && FallbackImageUrl is not null ? FallbackImageUrl : ImageUrl;

    /// <summary>Every stored image of this Meme (for hiding and deleting).</summary>
    public IEnumerable<string> StoredImages => new[] { ImageUrl, OriginalImageUrl, FallbackImageUrl }.OfType<string>().Distinct(StringComparer.Ordinal);

    public string? Transcript { get; set; }
    public string? Scene { get; set; }
    public MemeCard? Card { get; set; }

    /// <summary>Choice Tasks the Pipeline drafted; they become real Tasks when a Curator approves the Meme.</summary>
    public IReadOnlyList<GeneratedTask>? DraftTasks { get; set; }

    /// <summary>The critic's remaining concerns after the Pipeline's revision round (#20); empty when approved.</summary>
    public IReadOnlyList<CriticProblem>? CriticNotes { get; set; }

    /// <summary>Things a Curator should look at, e.g. "moderation:low:violence", "suspected-injection".</summary>
    public List<string> Flags { get; set; } = [];

    public Guid SubmittedBy { get; init; }

    /// <summary>Who approved or rejected the Meme, when, and why (rejections).</summary>
    public Guid? ReviewedBy { get; set; }

    public DateTimeOffset? ReviewedAt { get; set; }

    public string? ReviewNote { get; set; }

    /// <summary>Set while a Takedown Request is open: learners no longer see the Meme or its image.</summary>
    public DateTimeOffset? HiddenAt { get; set; }

    /// <summary>The Level the Meme's Tasks were approved into.</summary>
    public Guid? LevelId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public uint Version { get; set; }
}
