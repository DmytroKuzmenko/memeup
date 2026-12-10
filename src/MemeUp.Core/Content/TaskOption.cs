namespace MemeUp.Core.Content;

public sealed class TaskOption
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public required string Label { get; set; }
    public string? ImageUrl { get; set; }

    /// <summary>For choice types: whether selecting this option is part of the correct answer.</summary>
    public bool IsCorrect { get; set; }

    /// <summary>For text types: the expected text for this option.</summary>
    public string? CorrectAnswer { get; set; }
}
