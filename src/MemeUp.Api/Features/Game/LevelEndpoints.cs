using System.Security.Claims;
using MemeUp.Api.Infrastructure;
using MemeUp.Core.Persistence;
using MemeUp.Core.Progress;
using MemeUp.Core.Rules;
using Microsoft.AspNetCore.Http.HttpResults;

namespace MemeUp.Api.Features.Game;

internal static class LevelEndpoints
{
    public static async Task<Results<Ok<LevelIntro>, NotFound>> Intro(
        Guid levelId, ClaimsPrincipal user, LevelRunner runner, CancellationToken ct)
    {
        var learnerId = user.GetLearnerId();
        var level = await runner.FindPublishedLevelAsync(levelId, ct);
        if (level is null)
        {
            return TypedResults.NotFound();
        }

        var status = await runner.EffectiveStatusAsync(level, learnerId, ct);
        var tasks = await runner.LoadPublishedTasksAsync(levelId, ct);
        var progress = await runner.FindProgressAsync(levelId, learnerId, ct);

        return TypedResults.Ok(new LevelIntro(
            level.Id, level.ThemeId, level.Name, level.HeaderText, level.OrderIndex,
            tasks.Count, Scoring.MaxScore(tasks), status, progress?.ReplayAvailableAt));
    }

    /// <summary>Starts or resumes a run. On a completed Level this starts a replay.</summary>
    public static Task<Results<Ok<TaskDelivery>, NotFound, ProblemHttpResult>> Start(
        Guid levelId, ClaimsPrincipal user, LevelRunner runner, MemeUpDbContext db, HttpContext http, CancellationToken ct) =>
        Run(levelId, user.GetLearnerId(), RunMode.Start, runner, db, http, ct);

    /// <summary>Returns the current Task, or the completed state, without starting a new run.</summary>
    public static Task<Results<Ok<TaskDelivery>, NotFound, ProblemHttpResult>> Next(
        Guid levelId, ClaimsPrincipal user, LevelRunner runner, MemeUpDbContext db, HttpContext http, CancellationToken ct) =>
        Run(levelId, user.GetLearnerId(), RunMode.Next, runner, db, http, ct);

    /// <summary>Replays a completed Level once its cooldown has passed.</summary>
    public static Task<Results<Ok<TaskDelivery>, NotFound, ProblemHttpResult>> Replay(
        Guid levelId, ClaimsPrincipal user, LevelRunner runner, MemeUpDbContext db, HttpContext http, CancellationToken ct) =>
        Run(levelId, user.GetLearnerId(), RunMode.Replay, runner, db, http, ct);

    private enum RunMode
    {
        Start,
        Next,
        Replay,
    }

    private static async Task<Results<Ok<TaskDelivery>, NotFound, ProblemHttpResult>> Run(
        Guid levelId, Guid learnerId, RunMode mode, LevelRunner runner, MemeUpDbContext db, HttpContext http, CancellationToken ct)
    {
        var level = await runner.FindPublishedLevelAsync(levelId, ct);
        if (level is null)
        {
            return TypedResults.NotFound();
        }

        if (await runner.EffectiveStatusAsync(level, learnerId, ct) == LevelStatus.Locked)
        {
            return GameProblems.LevelLocked();
        }

        var tasks = await runner.LoadPublishedTasksAsync(levelId, ct);
        if (tasks.Count == 0)
        {
            return GameProblems.LevelEmpty();
        }

        var maxScore = Scoring.MaxScore(tasks);
        var progress = await runner.FindProgressAsync(levelId, learnerId, ct);
        var taskProgress = await runner.LoadTaskProgressAsync(levelId, learnerId, ct);

        if (progress is null)
        {
            if (mode == RunMode.Replay)
            {
                return GameProblems.LevelNotCompleted();
            }

            progress = runner.BeginFirstRun(levelId, learnerId, maxScore);
        }
        else if (progress.Status == LevelStatus.Completed)
        {
            if (mode == RunMode.Next)
            {
                return TypedResults.Ok(new TaskDelivery(
                    levelId, DeliveryStatus.LevelCompleted, null, LevelRunner.Snapshot(tasks, taskProgress)));
            }

            if (runner.ReplayCooldownRemaining(progress) is { } remaining)
            {
                return GameProblems.ReplayCooldown(http, remaining);
            }

            await runner.BeginNewRunAsync(progress, taskProgress, maxScore, ct);
        }
        else if (mode == RunMode.Replay)
        {
            return GameProblems.LevelNotCompleted();
        }

        var delivery = await runner.DeliverNextAsync(level, tasks, progress, taskProgress, ct);
        await db.SaveChangesAsync(ct);
        return TypedResults.Ok(delivery);
    }
}
