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
    Guid LevelId, Guid ThemeId, string Name, string? HeaderText, int OrderIndex,
    int TasksCount, int MaxScore, LevelStatus Status, DateTimeOffset? ReplayAvailableAt);

public enum DeliveryStatus
{
    TaskReady,
    LevelCompleted,
}

public sealed record TaskDelivery(Guid LevelId, DeliveryStatus Status, GameTask? Task, LevelRunProgress Progress);

/// <param name="MatchTargets">
/// Matching only: the right-hand values, shuffled and de-duplicated, so the Learner can pair them with
/// <paramref name="Options"/> without the response revealing which belongs to which.
/// </param>
/// <param name="MemeId">The Meme the Task is about, for attribution and "Melden / Entfernen"; null for hand-made Tasks.</param>
/// <param name="Attribution">Who made the Meme, shown with <paramref name="ImageSourceUrl"/>.</param>
public sealed record GameTask(
    Guid Id, TaskType Type, string? HeaderText, string? ImageUrl, string? ImageSourceUrl, Guid? MemeId, string? Attribution,
    IReadOnlyList<GameTaskOption> Options, IReadOnlyList<string>? MatchTargets,
    int OrderIndex, int? TimeLimitSec, int AttemptNumber, Guid AttemptToken);

public sealed record GameTaskOption(Guid Id, string Label, string? ImageUrl);

public sealed record LevelRunProgress(int CompletedTasks, int TotalTasks, int Score, int MaxScore);

public sealed record TextAnswerDto(Guid OptionId, string? Text);

/// <param name="ExplanationLanguage">
/// The Learner's Explanation Language: the UI language, or De for "Erklär's auf Deutsch". Defaults to En.
/// </param>
/// <param name="FreeText">Free-Answer Tasks only: the Learner's own answer, at most 500 characters.</param>
public sealed record SubmitAnswerRequest(
    Guid AttemptToken,
    IReadOnlyList<Guid>? SelectedOptionIds,
    IReadOnlyList<TextAnswerDto>? TextAnswers,
    ExplanationLanguage? ExplanationLanguage = null,
    string? FreeText = null);

/// <summary>AI grading of a Free-Answer Task, with feedback in the Learner's Explanation Language.</summary>
/// <param name="Cached">True when the same answer had been graded before (exact match), so no model was called.</param>
/// <param name="ReferenceAnswer">One good answer, once the Task is settled.</param>
public sealed record AnswerGradeDto(int Score, int PassScore, string Feedback, string? Correction, bool Cached, string? ReferenceAnswer);

/// <summary>Why the Meme is funny, from its Meme Card, in the requested Explanation Language.</summary>
public sealed record MemeExplanationDto(ExplanationLanguage Language, string Translation, string Humour, string? Kulturnotiz);

public sealed record TaskExplanationDto(string? ExplanationText, MemeExplanationDto? Meme);

public sealed record SubmitAnswerResponse(
    AttemptOutcome Outcome,
    int AttemptNumber,
    int AttemptsLeft,
    int PointsEarned,
    bool TaskCompleted,
    bool LevelCompleted,
    LevelRunProgress Progress,
    string? ExplanationText,
    MemeExplanationDto? Meme = null,
    AnswerGradeDto? Grade = null);
