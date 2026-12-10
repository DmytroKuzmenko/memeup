namespace MemeUp.Core.Content;

/// <summary>An ordered set of Tasks within a Theme that a Learner unlocks and completes as a unit.</summary>
public sealed class Level : ITimestamped, IOrdered
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid ThemeId { get; set; }
    public Theme? Theme { get; set; }
    public required string Name { get; set; }
    public string? ImageUrl { get; set; }
    public string? HeaderText { get; set; }
    public int OrderIndex { get; set; }

    /// <summary>Default time limit for Tasks that do not set their own.</summary>
    public int? TimeLimitSec { get; set; }

    public PublishStatus Status { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    /// <summary>Optimistic concurrency token (PostgreSQL xmin); Curator edits must send the version they read.</summary>
    public uint Version { get; set; }

    public List<TaskItem> Tasks { get; } = [];
}
