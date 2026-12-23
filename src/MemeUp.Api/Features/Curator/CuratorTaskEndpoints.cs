using MemeUp.Core.Content;
using MemeUp.Core.Persistence;
using MemeUp.Core.Rules;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace MemeUp.Api.Features.Curator;

internal static class CuratorTaskEndpoints
{
    public static async Task<Results<Ok<List<TaskDto>>, NotFound>> List(Guid levelId, MemeUpDbContext db, CancellationToken ct)
    {
        if (!await db.Levels.AnyAsync(l => l.Id == levelId, ct))
        {
            return TypedResults.NotFound();
        }

        var tasks = await db.Tasks.AsNoTracking().Where(t => t.LevelId == levelId).ToListAsync(ct);
        return TypedResults.Ok(tasks.OrderBy(t => t.OrderIndex).ThenBy(t => t.CreatedAt).Select(ToDto).ToList());
    }

    public static async Task<Results<Ok<TaskDto>, NotFound>> Get(Guid taskId, MemeUpDbContext db, CancellationToken ct) =>
        await db.Tasks.AsNoTracking().FirstOrDefaultAsync(t => t.Id == taskId, ct) is { } task
            ? TypedResults.Ok(ToDto(task))
            : TypedResults.NotFound();

    public static async Task<Results<Created<TaskDto>, NotFound, ValidationProblem>> Create(
        Guid levelId, TaskRequest request, MemeUpDbContext db, CancellationToken ct)
    {
        if (!await db.Levels.AnyAsync(l => l.Id == levelId, ct))
        {
            return TypedResults.NotFound();
        }

        var siblings = await db.Tasks.Where(t => t.LevelId == levelId).ToListAsync(ct);
        var task = new TaskItem { LevelId = levelId, OrderIndex = CuratorPersistence.NextOrderIndex(siblings) };
        Apply(task, request);

        if (Validate(task, request) is { Count: > 0 } errors)
        {
            return CuratorProblems.Validation(errors);
        }

        db.Tasks.Add(task);
        await db.SaveChangesAsync(ct);
        return TypedResults.Created($"/api/curator/tasks/{task.Id}", ToDto(task));
    }

    /// <summary>
    /// Replaces the Task, options included. Options live in one jsonb column, so this is a single-row update
    /// (the prototype needed a two-phase save for its options table).
    /// </summary>
    public static async Task<Results<Ok<TaskDto>, NotFound, ValidationProblem, ProblemHttpResult>> Update(
        Guid taskId, TaskRequest request, MemeUpDbContext db, CancellationToken ct)
    {
        var task = await db.Tasks.Include(t => t.Level).FirstOrDefaultAsync(t => t.Id == taskId, ct);
        if (task is null)
        {
            return TypedResults.NotFound();
        }

        var unpublishing = task.Status == PublishStatus.Published && request.Status != PublishStatus.Published;
        if (unpublishing && task.Level!.Status == PublishStatus.Published
            && !await db.Tasks.AnyAsync(t => t.LevelId == task.LevelId && t.Id != taskId && t.Status == PublishStatus.Published, ct))
        {
            return CuratorProblems.LevelHasNoPublishedTasks();
        }

        if (!db.ExpectVersion(task, request.Version))
        {
            return CuratorProblems.VersionConflict();
        }

        Apply(task, request);

        if (Validate(task, request) is { Count: > 0 } errors)
        {
            return CuratorProblems.Validation(errors);
        }

        return await db.TrySaveAsync(ct) ? TypedResults.Ok(ToDto(task)) : CuratorProblems.VersionConflict();
    }

    public static async Task<Results<NoContent, NotFound, ProblemHttpResult>> Delete(Guid taskId, MemeUpDbContext db, CancellationToken ct)
    {
        var task = await db.Tasks.FirstOrDefaultAsync(t => t.Id == taskId, ct);
        if (task is null)
        {
            return TypedResults.NotFound();
        }

        if (task.Status == PublishStatus.Published)
        {
            return CuratorProblems.UnpublishFirst();
        }

        db.Tasks.Remove(task);
        await db.SaveChangesAsync(ct);
        return TypedResults.NoContent();
    }

    public static async Task<Results<NoContent, NotFound, ProblemHttpResult>> Reorder(
        Guid levelId, OrderRequest request, MemeUpDbContext db, CancellationToken ct)
    {
        var tasks = await db.Tasks.Where(t => t.LevelId == levelId).ToListAsync(ct);
        if (tasks.Count == 0 && !await db.Levels.AnyAsync(l => l.Id == levelId, ct))
        {
            return TypedResults.NotFound();
        }

        if (!CuratorPersistence.ApplyOrder(tasks, request.Ids))
        {
            return CuratorProblems.OrderMismatch();
        }

        await db.SaveChangesAsync(ct);
        return TypedResults.NoContent();
    }

    private static void Apply(TaskItem task, TaskRequest request)
    {
        task.Type = request.Type;
        task.HeaderText = request.HeaderText;
        task.ImageUrl = request.ImageUrl;
        task.ImageSourceUrl = request.ImageSourceUrl;
        if (task.ExplanationText != request.ExplanationText)
        {
            // Translations describe the old text; the Learner sees the edited English until they are regenerated.
            task.ExplanationTranslations = null;
        }

        task.ExplanationText = request.ExplanationText;
        task.TimeLimitSec = request.TimeLimitSec;
        task.Rubric = request.Type.IsFreeAnswer() && !string.IsNullOrWhiteSpace(request.Rubric) ? request.Rubric.Trim() : null;
        task.ReferenceAnswer = request.Type.IsFreeAnswer() && !string.IsNullOrWhiteSpace(request.ReferenceAnswer) ? request.ReferenceAnswer.Trim() : null;
        task.PointsAttempt1 = request.PointsAttempt1;
        task.PointsAttempt2 = request.PointsAttempt2;
        task.PointsAttempt3 = request.PointsAttempt3;
        task.Status = request.Status;

        task.Options.Clear();
        task.Options.AddRange((request.Options ?? []).Select(o => new TaskOption
        {
            // Keep ids stable across edits so an open attempt's answer still maps to its option.
            Id = o.Id is { } id && id != Guid.Empty ? id : Guid.CreateVersion7(),
            Label = o.Label?.Trim() ?? string.Empty,
            ImageUrl = o.ImageUrl,
            IsCorrect = o.IsCorrect,
            CorrectAnswer = string.IsNullOrWhiteSpace(o.CorrectAnswer) ? null : o.CorrectAnswer.Trim(),
        }));
    }

    private static Dictionary<string, string[]> Validate(TaskItem task, TaskRequest request)
    {
        var errors = TaskValidator.Validate(task).ToDictionary(e => e.Key, e => e.Value);
        CuratorValidation.Url(errors, "imageUrl", request.ImageUrl);
        CuratorValidation.Url(errors, "imageSourceUrl", request.ImageSourceUrl);
        if (task.Options.Any(o => !CuratorValidation.IsAcceptableUrl(o.ImageUrl)))
        {
            errors["options"] = [.. errors.GetValueOrDefault("options", []), "InvalidUrl"];
        }

        return errors;
    }

    private static TaskDto ToDto(TaskItem t) => new(
        t.Id, t.LevelId, t.Type, t.HeaderText, t.ImageUrl, t.ImageSourceUrl, t.ExplanationText, t.OrderIndex, t.TimeLimitSec,
        t.PointsAttempt1, t.PointsAttempt2, t.PointsAttempt3, t.Status,
        [.. t.Options.Select(o => new TaskOptionDto(o.Id, o.Label, o.ImageUrl, o.IsCorrect, o.CorrectAnswer))],
        t.Version, t.Rubric, t.ReferenceAnswer);
}
