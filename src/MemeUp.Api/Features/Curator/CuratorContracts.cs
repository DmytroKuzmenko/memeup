using MemeUp.Core.Content;

namespace MemeUp.Api.Features.Curator;

public sealed record ThemeRequest(string Name, string? ImageUrl, PublishStatus Status, uint Version = 0);

public sealed record ThemeDto(Guid Id, string Name, string? ImageUrl, int OrderIndex, PublishStatus Status, int LevelCount, uint Version);

public sealed record LevelRequest(
    string Name, string? ImageUrl, string? HeaderText, int? TimeLimitSec, PublishStatus Status, uint Version = 0);

public sealed record LevelDto(
    Guid Id, Guid ThemeId, string Name, string? ImageUrl, string? HeaderText, int OrderIndex, int? TimeLimitSec,
    PublishStatus Status, int TaskCount, int PublishedTaskCount, uint Version);

public sealed record TaskOptionDto(Guid? Id, string Label, string? ImageUrl, bool IsCorrect, string? CorrectAnswer);

public sealed record TaskRequest(
    TaskType Type,
    string? HeaderText,
    string? ImageUrl,
    string? ImageSourceUrl,
    string? ExplanationText,
    int? TimeLimitSec,
    int PointsAttempt1,
    int PointsAttempt2,
    int PointsAttempt3,
    PublishStatus Status,
    IReadOnlyList<TaskOptionDto> Options,
    uint Version = 0,
    string? Rubric = null,
    string? ReferenceAnswer = null);

/// <summary>The full Task including correct answers. Only ever returned to Curators.</summary>
public sealed record TaskDto(
    Guid Id, Guid LevelId, TaskType Type, string? HeaderText, string? ImageUrl, string? ImageSourceUrl, string? ExplanationText,
    int OrderIndex, int? TimeLimitSec, int PointsAttempt1, int PointsAttempt2, int PointsAttempt3, PublishStatus Status,
    IReadOnlyList<TaskOptionDto> Options, uint Version, string? Rubric, string? ReferenceAnswer);

/// <summary>The complete new order of siblings, by id.</summary>
public sealed record OrderRequest(IReadOnlyList<Guid> Ids);

public sealed record MediaDto(string Url, string ContentType, long Length);
