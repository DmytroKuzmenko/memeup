using MemeUp.Core.Content;
using MemeUp.Core.Persistence;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace MemeUp.Api.Features.Curator;

internal static class CuratorThemeEndpoints
{
    public static async Task<Ok<List<ThemeDto>>> List(MemeUpDbContext db, CancellationToken ct) =>
        TypedResults.Ok(await db.Themes.AsNoTracking()
            .OrderBy(t => t.OrderIndex).ThenBy(t => t.Name)
            .Select(t => new ThemeDto(t.Id, t.Name, t.ImageUrl, t.OrderIndex, t.Status, t.Levels.Count, t.Version))
            .ToListAsync(ct));

    public static async Task<Results<Created<ThemeDto>, ValidationProblem>> Create(
        ThemeRequest request, MemeUpDbContext db, CancellationToken ct)
    {
        if (Validate(request) is { Count: > 0 } errors)
        {
            return CuratorProblems.Validation(errors);
        }

        var siblings = await db.Themes.ToListAsync(ct);
        var theme = new Theme
        {
            Name = request.Name.Trim(),
            ImageUrl = request.ImageUrl,
            Status = request.Status,
            OrderIndex = CuratorPersistence.NextOrderIndex(siblings),
        };
        db.Themes.Add(theme);
        await db.SaveChangesAsync(ct);

        return TypedResults.Created($"/api/curator/themes/{theme.Id}", ToDto(theme, 0));
    }

    public static async Task<Results<Ok<ThemeDto>, NotFound, ValidationProblem, ProblemHttpResult>> Update(
        Guid themeId, ThemeRequest request, MemeUpDbContext db, CancellationToken ct)
    {
        if (Validate(request) is { Count: > 0 } errors)
        {
            return CuratorProblems.Validation(errors);
        }

        var theme = await db.Themes.FirstOrDefaultAsync(t => t.Id == themeId, ct);
        if (theme is null)
        {
            return TypedResults.NotFound();
        }

        if (!db.ExpectVersion(theme, request.Version))

        {

            return CuratorProblems.VersionConflict();

        }

        theme.Name = request.Name.Trim();
        theme.ImageUrl = request.ImageUrl;
        theme.Status = request.Status;

        if (!await db.TrySaveAsync(ct))
        {
            return CuratorProblems.VersionConflict();
        }

        var levelCount = await db.Levels.CountAsync(l => l.ThemeId == themeId, ct);
        return TypedResults.Ok(ToDto(theme, levelCount));
    }

    public static async Task<Results<NoContent, NotFound, ProblemHttpResult>> Delete(
        Guid themeId, MemeUpDbContext db, CancellationToken ct)
    {
        var theme = await db.Themes.FirstOrDefaultAsync(t => t.Id == themeId, ct);
        if (theme is null)
        {
            return TypedResults.NotFound();
        }

        if (theme.Status == PublishStatus.Published)
        {
            return CuratorProblems.UnpublishFirst();
        }

        db.Themes.Remove(theme);
        await db.SaveChangesAsync(ct);
        return TypedResults.NoContent();
    }

    public static async Task<Results<NoContent, ProblemHttpResult>> Reorder(
        OrderRequest request, MemeUpDbContext db, CancellationToken ct)
    {
        var themes = await db.Themes.ToListAsync(ct);
        if (!CuratorPersistence.ApplyOrder(themes, request.Ids))
        {
            return CuratorProblems.OrderMismatch();
        }

        await db.SaveChangesAsync(ct);
        return TypedResults.NoContent();
    }

    private static Dictionary<string, string[]> Validate(ThemeRequest request)
    {
        var errors = CuratorValidation.Name(request.Name);
        CuratorValidation.Url(errors, "imageUrl", request.ImageUrl);
        return errors;
    }

    private static ThemeDto ToDto(Theme t, int levelCount) =>
        new(t.Id, t.Name, t.ImageUrl, t.OrderIndex, t.Status, levelCount, t.Version);
}
