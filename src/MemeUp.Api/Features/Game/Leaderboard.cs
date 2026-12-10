using System.Security.Claims;
using MemeUp.Api.Infrastructure;
using MemeUp.Core.Persistence;
using MemeUp.Core.Progress;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace MemeUp.Api.Features.Game;

public enum LeaderboardPeriod
{
    AllTime,
    ThisWeek,
    ThisMonth,
}

/// <summary>A leaderboard row. Shows only the public name, never an email or account id.</summary>
public sealed record LeaderboardEntry(int Rank, string Name, int Score, bool IsMe);

internal static class Leaderboard
{
    private const int Size = 100;

    /// <summary>Sum of best Level scores per Learner, optionally limited to a period (by completion time), Theme or Level.</summary>
    public static async Task<Ok<List<LeaderboardEntry>>> Get(
        ClaimsPrincipal user,
        MemeUpDbContext db,
        TimeProvider clock,
        CancellationToken ct,
        LeaderboardPeriod period = LeaderboardPeriod.AllTime,
        Guid? themeId = null,
        Guid? levelId = null)
    {
        var me = user.GetLearnerId();
        var progress = db.LevelProgress.AsNoTracking().Where(p => p.BestScore > 0);

        if (PeriodStart(period, clock.GetUtcNow()) is { } start)
        {
            progress = progress.Where(p => p.LastCompletedAt >= start);
        }

        if (levelId is { } level)
        {
            progress = progress.Where(p => p.LevelId == level);
        }
        else if (themeId is { } theme)
        {
            progress = progress.Where(p => db.Levels.Any(l => l.Id == p.LevelId && l.ThemeId == theme));
        }

        var rows = await progress
            .GroupBy(p => p.LearnerId)
            .Select(g => new { LearnerId = g.Key, Score = g.Sum(p => p.BestScore) })
            .OrderByDescending(x => x.Score).ThenBy(x => x.LearnerId)
            .Take(Size)
            .Join(db.Users, x => x.LearnerId, a => a.Id, (x, a) => new { x.LearnerId, x.Score, a.DisplayName, a.IsGuest })
            .ToListAsync(ct);

        var ranked = rows
            .OrderByDescending(r => r.Score).ThenBy(r => r.LearnerId)
            .Select((r, i) => new LeaderboardEntry(
                i + 1,
                string.IsNullOrWhiteSpace(r.DisplayName) ? Core.Accounts.Account.PseudonymFor(r.LearnerId, r.IsGuest) : r.DisplayName,
                r.Score,
                r.LearnerId == me))
            .ToList();

        return TypedResults.Ok(ranked);
    }

    private static DateTimeOffset? PeriodStart(LeaderboardPeriod period, DateTimeOffset now)
    {
        var today = new DateTimeOffset(now.UtcDateTime.Date, TimeSpan.Zero);
        return period switch
        {
            LeaderboardPeriod.ThisWeek => today.AddDays(-(((int)today.DayOfWeek + 6) % 7)), // Monday, as in Germany
            LeaderboardPeriod.ThisMonth => new DateTimeOffset(now.Year, now.Month, 1, 0, 0, 0, TimeSpan.Zero),
            _ => null,
        };
    }
}
