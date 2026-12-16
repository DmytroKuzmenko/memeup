namespace MemeUp.Core.Memes;

/// <summary>
/// A Curator's correction of Pipeline output: the version before and after, as JSON. These pairs show where the
/// models go wrong and become new Golden Set cases (#33).
/// </summary>
public sealed class MemeEdit
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid MemeId { get; init; }
    public Guid CuratorId { get; init; }
    public DateTimeOffset EditedAt { get; init; }
    public required string BeforeJson { get; init; }
    public required string AfterJson { get; init; }
}
