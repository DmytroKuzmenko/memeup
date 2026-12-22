using MemeUp.Api.Infrastructure;
using MemeUp.Core.Content;
using MemeUp.Core.Persistence;
using MemeUp.Core.Progress;
using MemeUp.Core.Rules;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace MemeUp.Api.Features.Game;

internal static class ThemeQueries
{
    public static async Task<Ok<List<ThemeSummary>>> GetThemes(
        ClaimsPrincipal user, MemeUpDbContext db, CancellationToken ct)
    {
        var learnerId = user.GetLearnerId();

        var themes = await db.Themes.AsNoTracking()
            .Where(t => t.Status == PublishStatus.Published)
            .OrderBy(t => t.OrderIndex).ThenBy(t => t.Name)
            .Select(t => new { t.Id, t.Name, t.ImageUrl, t.OrderIndex })
            .ToListAsync(ct);

        var levels = await LevelStats(
                db.Levels.Where(l => l.Status == PublishStatus.Published && l.Theme!.Status == PublishStatus.Published),
                db, learnerId)
            .ToListAsync(ct);

        var byTheme = levels.ToLookup(l => l.ThemeId);
        var result = themes.Select(t =>
        {
            var themeLevels = byTheme[t.Id].ToList();
            var completed = themeLevels.Count(l => l.Progress?.Status == LevelStatus.Completed);
            return new ThemeSummary(
                t.Id, t.Name, t.ImageUrl, t.OrderIndex,
                LevelsCompleted: completed,
                TotalLevels: themeLevels.Count,
                Score: themeLevels.Sum(l => l.Progress?.BestScore ?? 0),
                MaxScore: themeLevels.Sum(l => l.MaxScore),
                IsCompleted: themeLevels.Count > 0 && completed == themeLevels.Count);
        }).ToList();

        return TypedResults.Ok(result);
    }

    public static async Task<Results<Ok<List<LevelSummary>>, NotFound>> GetLevels(
        Guid themeId, ClaimsPrincipal user, MemeUpDbContext db, CancellationToken ct)
    {
        var learnerId = user.GetLearnerId();

        var themeExists = await db.Themes.AnyAsync(t => t.Id == themeId && t.Status == PublishStatus.Published, ct);
        if (!themeExists)
        {
            return TypedResults.NotFound();
        }

        var levels = await LevelStats(
                db.Levels.Where(l => l.ThemeId == themeId && l.Status == PublishStatus.Published),
                db, learnerId)
            .ToListAsync(ct);

        var statuses = LevelLocking.Compute(levels.Select(l =>
            new LevelLockInput(l.Id, l.OrderIndex, l.Progress?.Status ?? LevelStatus.NotStarted)));

        var result = levels
            .OrderBy(l => l.OrderIndex).ThenBy(l => l.Name)
            .Select(l => new LevelSummary(
                l.Id, l.Name, l.ImageUrl, l.HeaderText, l.OrderIndex,
                statuses[l.Id],
                Score: l.Progress?.BestScore ?? 0,
                MaxScore: l.MaxScore))
            .ToList();

        return TypedResults.Ok(result);
    }

    /// <summary>One row per Level with its max score and the Learner's progress, in a single query.</summary>
    private static IQueryable<LevelStatsRow> LevelStats(IQueryable<Level> levels, MemeUpDbContext db, Guid learnerId) =>
        levels.AsNoTracking().Select(l => new LevelStatsRow(
            l.Id, l.ThemeId, l.Name, l.ImageUrl, l.HeaderText, l.OrderIndex,
            l.Tasks.AsQueryable().Where(PlayableTasks.Filter(db.Memes)).Sum(t => t.PointsAttempt1),
            db.LevelProgress
                .Where(p => p.LevelId == l.Id && p.LearnerId == learnerId)
                .Select(p => new LevelProgressRow(p.Status, p.BestScore))
                .FirstOrDefault()));

    private sealed record LevelStatsRow(
        Guid Id, Guid ThemeId, string Name, string? ImageUrl, string? HeaderText, int OrderIndex,
        int MaxScore, LevelProgressRow? Progress);

    private sealed record LevelProgressRow(LevelStatus Status, int BestScore);
}
