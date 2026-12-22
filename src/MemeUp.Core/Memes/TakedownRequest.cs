using MemeUp.Core.Persistence;

namespace MemeUp.Core.Memes;

public enum TakedownReason
{
    /// <summary>The reporter holds rights to the image or represents someone who does.</summary>
    Copyright = 0,
    Offensive = 1,
    Incorrect = 2,
    Other = 3,
}

public enum TakedownStatus
{
    Open = 0,

    /// <summary>A Curator found the Meme fine and showed it again.</summary>
    Restored = 1,

    /// <summary>A Curator removed the Meme for good, including its stored images.</summary>
    Removed = 2,
}

/// <summary>A "Melden / Entfernen" report against a Meme. The Meme is hidden until a Curator decides (CONTEXT.md).</summary>
public sealed class TakedownRequest : ITimestamped
{
    public const int MaxMessageLength = 1000;
    public const int MaxContactLength = 200;

    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid MemeId { get; init; }
    public TakedownReason Reason { get; init; }
    public string? Message { get; init; }

    /// <summary>How to reach the reporter (optional). Cleared once the request is resolved: we keep no more than we need.</summary>
    public string? Contact { get; set; }

    /// <summary>The signed-in Learner who reported it; null for anonymous reports.</summary>
    public Guid? ReporterId { get; init; }

    public TakedownStatus Status { get; set; } = TakedownStatus.Open;
    public Guid? ResolvedBy { get; set; }
    public DateTimeOffset? ResolvedAt { get; set; }
    public string? ResolutionNote { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
