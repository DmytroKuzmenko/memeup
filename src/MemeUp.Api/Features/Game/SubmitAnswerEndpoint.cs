using System.Security.Claims;
using MemeUp.Api.Infrastructure;
using MemeUp.Core.Content;
using MemeUp.Core.Persistence;
using MemeUp.Core.Progress;
using MemeUp.Core.Rules;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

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
        TimeProvider clock,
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

        var task = await db.Tasks.FirstOrDefaultAsync(t => t.Id == taskId && t.Status == PublishStatus.Published, ct);
        if (task is null)
        {
            return TypedResults.NotFound();
        }

        var now = clock.GetUtcNow();
        AttemptOutcome outcome;
        if (attempt.IsExpiredAt(now))
        {
            outcome = AttemptOutcome.Timeout;
        }
        else
        {
            var check = AnswerChecker.Check(task, ToAnswer(request));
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

        return TypedResults.Ok(new SubmitAnswerResponse(
            outcome,
            attemptNumber,
            AttemptsLeft: current.IsCompleted ? 0 : maxAttempts - attemptNumber,
            PointsEarned: points,
            TaskCompleted: current.IsCompleted,
            LevelCompleted: levelCompleted,
            Progress: LevelRunner.Snapshot(tasks, taskProgress),
            // The explanation is the teaching moment: show it once the Task is settled, right or wrong.
            ExplanationText: current.IsCompleted ? task.ExplanationText : null));
    }

    private static Answer ToAnswer(SubmitAnswerRequest request) => new(
        request.SelectedOptionIds ?? [],
        [.. (request.TextAnswers ?? []).Select(a => new TextAnswer(a.OptionId, a.Text))]);

    private static string? Truncate(string value, int max) =>
        string.IsNullOrEmpty(value) ? null : value.Length <= max ? value : value[..max];
}
