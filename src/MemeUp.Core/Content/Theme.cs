namespace MemeUp.Core.Content;

/// <summary>A top-level group of Memes about one area of German life (see CONTEXT.md).</summary>
public sealed class Theme : ITimestamped, IOrdered
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public required string Name { get; set; }
    public string? ImageUrl { get; set; }
    public int OrderIndex { get; set; }
    public PublishStatus Status { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    /// <summary>Optimistic concurrency token (PostgreSQL xmin); Curator edits must send the version they read.</summary>
    public uint Version { get; set; }

    public List<Level> Levels { get; } = [];
}
