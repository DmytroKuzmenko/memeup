namespace MemeUp.Core.Memes;

public enum PipelineRunStatus
{
    Queued = 0,
    Running = 1,
    Succeeded = 2,
    Failed = 3,
}

public enum PipelineStepStatus
{
    Running = 0,
    Succeeded = 1,
    Failed = 2,
    Skipped = 3,
}

/// <summary>One execution of the Pipeline for one Meme (CONTEXT.md), with its steps.</summary>
public sealed class PipelineRun
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid MemeId { get; init; }
    public PipelineRunStatus Status { get; set; } = PipelineRunStatus.Queued;

    /// <summary>How many times a worker claimed this run (crash recovery re-queues it).</summary>
    public int Attempts { get; set; }

    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset? StartedAt { get; set; }
    public DateTimeOffset? FinishedAt { get; set; }
    public string? Error { get; set; }
    public List<PipelineStep> Steps { get; } = [];
}

/// <summary>A step inside a Pipeline Run (stored as JSON next to the run).</summary>
public sealed class PipelineStep
{
    public required string Name { get; init; }
    public PipelineStepStatus Status { get; set; }
    public DateTimeOffset StartedAt { get; init; }
    public DateTimeOffset? FinishedAt { get; set; }
    public string? Detail { get; set; }
    public string? Error { get; set; }
}
