using MemeUp.Core.Content;
using MemeUp.Core.Persistence;
using MemeUp.Core.Rules;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace MemeUp.Api.Features.Curator;

internal static class CuratorLevelEndpoints
{
    public static async Task<Results<Ok<List<LevelDto>>, NotFound>> List(Guid themeId, MemeUpDbContext db, CancellationToken ct)
    {
        if (!await db.Themes.AnyAsync(t => t.Id == themeId, ct))
        {
            return TypedResults.NotFound();
        }

        return TypedResults.Ok(await db.Levels.AsNoTracking()
            .Where(l => l.ThemeId == themeId)
            .OrderBy(l => l.OrderIndex).ThenBy(l => l.Name)
            .Select(l => new LevelDto(
                l.Id, l.ThemeId, l.Name, l.ImageUrl, l.HeaderText, l.OrderIndex, l.TimeLimitSec, l.Status,
                l.Tasks.Count, l.Tasks.Count(t => t.Status == PublishStatus.Published), l.Version))
            .ToListAsync(ct));
    }

    public static async Task<Results<Created<LevelDto>, NotFound, ValidationProblem, ProblemHttpResult>> Create(
        Guid themeId, LevelRequest request, MemeUpDbContext db, CancellationToken ct)
    {
        if (Validate(request) is { Count: > 0 } errors)
        {
            return CuratorProblems.Validation(errors);
        }

        if (!await db.Themes.AnyAsync(t => t.Id == themeId, ct))
        {
            return TypedResults.NotFound();
        }

        if (request.Status == PublishStatus.Published)
        {
            return CuratorProblems.LevelHasNoPublishedTasks(); // a new Level has no Tasks yet
        }

        var siblings = await db.Levels.Where(l => l.ThemeId == themeId).ToListAsync(ct);
        var level = new Level { ThemeId = themeId, Name = request.Name.Trim(), OrderIndex = CuratorPersistence.NextOrderIndex(siblings) };
        Apply(level, request);
        db.Levels.Add(level);
        await db.SaveChangesAsync(ct);

        return TypedResults.Created($"/api/curator/levels/{level.Id}", ToDto(level, 0, 0));
    }

    public static async Task<Results<Ok<LevelDto>, NotFound, ValidationProblem, ProblemHttpResult>> Update(
        Guid levelId, LevelRequest request, MemeUpDbContext db, CancellationToken ct)
    {
        if (Validate(request) is { Count: > 0 } errors)
        {
            return CuratorProblems.Validation(errors);
        }

        var level = await db.Levels.FirstOrDefaultAsync(l => l.Id == levelId, ct);
        if (level is null)
        {
            return TypedResults.NotFound();
        }

        var counts = await db.Tasks.Where(t => t.LevelId == levelId)
            .GroupBy(_ => 1)
            .Select(g => new { All = g.Count(), Published = g.Count(t => t.Status == PublishStatus.Published) })
            .FirstOrDefaultAsync(ct);

        if (request.Status == PublishStatus.Published && (counts?.Published ?? 0) == 0)
        {
            return CuratorProblems.LevelHasNoPublishedTasks();
        }

        if (!db.ExpectVersion(level, request.Version))

        {

            return CuratorProblems.VersionConflict();

        }

        Apply(level, request);

        return await db.TrySaveAsync(ct)
            ? TypedResults.Ok(ToDto(level, counts?.All ?? 0, counts?.Published ?? 0))
            : CuratorProblems.VersionConflict();
    }

    public static async Task<Results<NoContent, NotFound, ProblemHttpResult>> Delete(Guid levelId, MemeUpDbContext db, CancellationToken ct)
    {
        var level = await db.Levels.FirstOrDefaultAsync(l => l.Id == levelId, ct);
        if (level is null)
        {
            return TypedResults.NotFound();
        }

        if (level.Status == PublishStatus.Published)
        {
            return CuratorProblems.UnpublishFirst();
        }

        db.Levels.Remove(level);
        await db.SaveChangesAsync(ct);
        return TypedResults.NoContent();
    }

    public static async Task<Results<NoContent, NotFound, ProblemHttpResult>> Reorder(
        Guid themeId, OrderRequest request, MemeUpDbContext db, CancellationToken ct)
    {
        var levels = await db.Levels.Where(l => l.ThemeId == themeId).ToListAsync(ct);
        if (levels.Count == 0 && !await db.Themes.AnyAsync(t => t.Id == themeId, ct))
        {
            return TypedResults.NotFound();
        }

        if (!CuratorPersistence.ApplyOrder(levels, request.Ids))
        {
            return CuratorProblems.OrderMismatch();
        }

        await db.SaveChangesAsync(ct);
        return TypedResults.NoContent();
    }

    private static void Apply(Level level, LevelRequest request)
    {
        level.Name = request.Name.Trim();
        level.ImageUrl = request.ImageUrl;
        level.HeaderText = request.HeaderText;
        level.TimeLimitSec = request.TimeLimitSec;
        level.Status = request.Status;
    }

    private static Dictionary<string, string[]> Validate(LevelRequest request)
    {
        var errors = CuratorValidation.Name(request.Name);
        CuratorValidation.Url(errors, "imageUrl", request.ImageUrl);
        if (request.TimeLimitSec is { } limit && (limit < TaskValidator.MinTimeLimitSec || limit > TaskValidator.MaxTimeLimitSec))
        {
            errors["timeLimitSec"] = ["OutOfRange"];
        }

        return errors;
    }

    private static LevelDto ToDto(Level l, int taskCount, int publishedTaskCount) =>
        new(l.Id, l.ThemeId, l.Name, l.ImageUrl, l.HeaderText, l.OrderIndex, l.TimeLimitSec, l.Status, taskCount, publishedTaskCount, l.Version);
}
