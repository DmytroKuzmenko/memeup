using MemeUp.Core.Content;
using MemeUp.Core.Progress;

namespace MemeUp.Api.Features.Game;

public sealed record ThemeSummary(
    Guid Id, string Name, string? ImageUrl, int OrderIndex,
    int LevelsCompleted, int TotalLevels, int Score, int MaxScore, bool IsCompleted);

public sealed record LevelSummary(
    Guid Id, string Name, string? ImageUrl, string? HeaderText, int OrderIndex,
    LevelStatus Status, int Score, int MaxScore);

public sealed record LevelIntro(
    Guid LevelId, string Name, string? HeaderText, int OrderIndex,
    int TasksCount, int MaxScore, LevelStatus Status, DateTimeOffset? ReplayAvailableAt);

public enum DeliveryStatus
{
    TaskReady,
    LevelCompleted,
}

public sealed record TaskDelivery(Guid LevelId, DeliveryStatus Status, GameTask? Task, LevelRunProgress Progress);

public sealed record GameTask(
    Guid Id, TaskType Type, string? HeaderText, string? ImageUrl, string? ImageSourceUrl,
    IReadOnlyList<GameTaskOption> Options, int OrderIndex, int? TimeLimitSec, int AttemptNumber, Guid AttemptToken);

public sealed record GameTaskOption(Guid Id, string Label, string? ImageUrl);

public sealed record LevelRunProgress(int CompletedTasks, int TotalTasks, int Score, int MaxScore);

public sealed record TextAnswerDto(Guid OptionId, string? Text);

public sealed record SubmitAnswerRequest(
    Guid AttemptToken,
    IReadOnlyList<Guid>? SelectedOptionIds,
    IReadOnlyList<TextAnswerDto>? TextAnswers);

public sealed record SubmitAnswerResponse(
    AttemptOutcome Outcome,
    int AttemptNumber,
    int AttemptsLeft,
    int PointsEarned,
    bool TaskCompleted,
    bool LevelCompleted,
    LevelRunProgress Progress,
    string? ExplanationText);
