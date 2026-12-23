using System.Security.Claims;
using MemeUp.Api.Infrastructure;
using MemeUp.Core.Content;
using MemeUp.Core.Grading;
using MemeUp.Core.Persistence;
using MemeUp.Core.Progress;
using MemeUp.Core.Rules;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace MemeUp.Api.Features.Game;

internal static class SubmitAnswerEndpoint
{
    /// <summary>
    /// Scores one attempt. All changes are saved in a single SaveChanges (one transaction).
    /// A concurrent second submit of the same token fails the attempt's xmin check and gets 409.
    /// </summary>
    public static async Task<Results<Ok<SubmitAnswerResponse>, NotFound, ForbidHttpResult, ProblemHttpResult>> Submit(
        Guid taskId,
        SubmitAnswerRequest request,
        ClaimsPrincipal user,
        HttpContext http,
        MemeUpDbContext db,
        LevelRunner runner,
        AnswerGrader grader,
        AiLearnerQuota quota,
        TimeProvider clock,
        IOptions<GameOptions> options,
        CancellationToken ct)
    {
        var learnerId = user.GetLearnerId();

        var attempt = await db.TaskAttempts.FirstOrDefaultAsync(a => a.Token == request.AttemptToken, ct);
        if (attempt is null)
        {
            return GameProblems.AttemptNotFound();
        }

        if (attempt.LearnerId != learnerId)
        {
            return TypedResults.Forbid();
        }

        if (attempt.TaskId != taskId)
        {
            return GameProblems.AttemptMismatch();
        }

        if (attempt.IsFinalized)
        {
            return GameProblems.AttemptFinalized();
        }

        var task = await db.Tasks.Where(PlayableTasks.Filter(db.Memes)).FirstOrDefaultAsync(t => t.Id == taskId, ct);
        if (task is null)
        {
            return TypedResults.NotFound();
        }

        var now = clock.GetUtcNow();
        var answer = ToAnswer(request);
        var language = request.ExplanationLanguage ?? ExplanationLanguage.En;
        var freeText = task.Type.IsFreeAnswer() ? AnswerGrader.Normalize(request.FreeText) : null;
        var empty = freeText is null ? IsEmpty(answer) : freeText.Length == 0;
        AttemptOutcome outcome;
        AnswerGrade? grade = null;
        if (attempt.IsExpiredAt(now) || (empty && IsAtDeadline(attempt, now, options.Value.TimerGrace)))
        {
            // Past the grace period, or the client's timer ran out before anything was entered.
            outcome = AttemptOutcome.Timeout;
        }
        else if (freeText is not null)
        {
            if (freeText.Length is 0 or > AnswerGrader.MaxAnswerLength)
            {
                return GameProblems.InvalidAnswer($"Write an answer of 1 to {AnswerGrader.MaxAnswerLength} characters.");
            }

            // Guard and exact cache first: both are free. Only a real model call spends the Learner's AI quota.
            // Grading happens before anything is saved, so if AI is unavailable (503) the attempt stays open.
            grade = AnswerGrader.Guard(freeText, language) ?? await grader.FindCachedAsync(task, freeText, language, ct);
            if (grade is null)
            {
                if (!quota.TryAcquire(user))
                {
                    return GameProblems.AiRateLimited(http);
                }

                grade = await grader.GradeAsync(task, freeText, language, ct);
            }

            outcome = grade.Passed ? AttemptOutcome.Correct : AttemptOutcome.Incorrect;
        }
        else
        {
            var check = AnswerChecker.Check(task, answer);
            if (!check.IsValid)
            {
                return GameProblems.InvalidAnswer(check.Error!);
            }

            outcome = check.IsCorrect ? AttemptOutcome.Correct : AttemptOutcome.Incorrect;
        }

        var maxAttempts = Scoring.MaxAttempts(task);
        var attemptNumber = Math.Min(attempt.AttemptNumber, maxAttempts);
        var points = outcome == AttemptOutcome.Correct ? Scoring.PointsFor(task, attemptNumber) : 0;
        var timeSpentSec = (int)Math.Max(0, Math.Round((now - attempt.StartedAt).TotalSeconds));

        var taskProgress = await runner.LoadTaskProgressAsync(task.LevelId, learnerId, ct);
        var current = taskProgress.FirstOrDefault(p => p.TaskId == task.Id);
        if (current is null)
        {
            current = new TaskProgress { LearnerId = learnerId, LevelId = task.LevelId, TaskId = task.Id };
            db.TaskProgress.Add(current);
            taskProgress.Add(current);
        }

        current.AttemptsUsed = Math.Max(current.AttemptsUsed, attemptNumber);
        current.TimeSpentSec += timeSpentSec;
        if (outcome == AttemptOutcome.Correct || attemptNumber >= maxAttempts)
        {
            current.IsCompleted = true;
            current.PointsEarned = points;
            current.CompletedAt = now;
        }

        attempt.IsFinalized = true;

        db.AttemptLogs.Add(new AttemptLog
        {
            LearnerId = learnerId,
            LevelId = task.LevelId,
            TaskId = task.Id,
            AttemptNumber = attemptNumber,
            Outcome = outcome,
            PointsAwarded = points,
            TimeSpentSec = timeSpentSec,
            StartedAt = attempt.StartedAt,
            SubmittedAt = now,
            ClientAgent = Truncate(http.Request.Headers.UserAgent.ToString(), 512),
            ClientTimeZone = Truncate(http.Request.Headers["X-Timezone"].ToString(), 64),
        });

        var tasks = await runner.LoadPublishedTasksAsync(task.LevelId, ct);
        var progress = await runner.FindProgressAsync(task.LevelId, learnerId, ct)
            ?? runner.BeginFirstRun(task.LevelId, learnerId, Scoring.MaxScore(tasks));
        var levelCompleted = runner.TryCompleteRun(progress, tasks, taskProgress);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return GameProblems.AttemptFinalized();
        }

        // The explanation is the teaching moment: show it once the Task is settled, right or wrong.
        var meme = current.IsCompleted ? await ExplanationEndpoint.MemeExplanationAsync(db, task, language, ct) : null;

        return TypedResults.Ok(new SubmitAnswerResponse(
            outcome,
            attemptNumber,
            AttemptsLeft: current.IsCompleted ? 0 : maxAttempts - attemptNumber,
            PointsEarned: points,
            TaskCompleted: current.IsCompleted,
            LevelCompleted: levelCompleted,
            Progress: LevelRunner.Snapshot(tasks, taskProgress),
            ExplanationText: current.IsCompleted ? task.ExplanationFor(language) : null,
            Meme: meme,
            Grade: grade is null ? null : new AnswerGradeDto(
                grade.Score, AnswerGrader.PassScore, grade.Feedback, grade.Correction, grade.Source == GradeSource.Cache,
                current.IsCompleted ? task.ReferenceAnswer : null)));
    }

    private static Answer ToAnswer(SubmitAnswerRequest request) => new(
        request.SelectedOptionIds ?? [],
        [.. (request.TextAnswers ?? []).Select(a => new TextAnswer(a.OptionId, a.Text))]);

    private static bool IsEmpty(Answer answer) =>
        answer.SelectedOptionIds.Count == 0 && answer.TextAnswers.All(a => string.IsNullOrWhiteSpace(a.Text));

    /// <summary>The visible time limit is over (the grace period only absorbs network latency).</summary>
    private static bool IsAtDeadline(TaskAttempt attempt, DateTimeOffset now, TimeSpan grace) =>
        attempt.ExpiresAt is { } expires && now >= expires - grace;

    private static string? Truncate(string value, int max) =>
        string.IsNullOrEmpty(value) ? null : value.Length <= max ? value : value[..max];
}
