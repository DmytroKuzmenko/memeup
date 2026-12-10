using System.Net.Http.Json;
using MemeUp.Api.Features.Auth;
using MemeUp.Api.Features.Game;
using MemeUp.Api.Tests.Infrastructure;
using MemeUp.Core.Content;
using Microsoft.EntityFrameworkCore;
using static MemeUp.Api.Tests.Infrastructure.ContentBuilder;

namespace MemeUp.Api.Tests;

[Collection(ApiTestGroup.Name)]
public sealed class LeaderboardTests(ApiFactory api)
{
    /// <summary>Plays the Theme's only Level, answering correctly on the given attempt (1 or 2).</summary>
    private static async Task PlayAsync(GameClient game, Level level, TaskItem task, int correctOnAttempt)
    {
        var delivery = await game.StartOkAsync(level.Id);
        if (correctOnAttempt == 2)
        {
            await game.SubmitOkAsync(task.Id, GameClient.WrongChoice(delivery.Task!, task));
            delivery = await GameClient.ReadAsync<TaskDelivery>(await game.NextAsync(level.Id));
        }

        await game.AnswerCorrectlyAsync(delivery.Task!, task);
    }

    private static Task<List<LeaderboardEntry>> BoardAsync(GameClient game, string query) =>
        game.Http.GetFromJsonAsync<List<LeaderboardEntry>>($"/api/game/leaderboard?{query}", GameClient.Json)!;

    [Fact]
    public async Task Ranks_learners_by_best_score_and_shows_only_public_names()
    {
        var task = Choice(p1: 10, p2: 5);
        var level = Level(task);
        var theme = Theme(level);
        await api.SeedAsync(db => db.Themes.Add(theme));

        var email = $"anna-{Guid.NewGuid():N}@example.de";
        var registered = await GameClient.ReadAsync<AuthResponse>(await api.CreateClient().PostAsJsonAsync(
            "/api/auth/register", new RegisterRequest(email, "correct horse battery", null), GameClient.Json));
        var anna = new GameClient(api.CreateBearerClient(registered.AccessToken));
        var (guest, _) = await api.SignInAsGuestAsync();

        await PlayAsync(guest, level, task, correctOnAttempt: 1);
        await PlayAsync(anna, level, task, correctOnAttempt: 2);

        var board = await BoardAsync(anna, $"themeId={theme.Id}");

        Assert.Equal([10, 5], board.Select(e => e.Score));
        Assert.Equal([1, 2], board.Select(e => e.Rank));
        Assert.StartsWith("Gast ", board[0].Name, StringComparison.Ordinal);
        Assert.True(board[1].IsMe);
        Assert.DoesNotContain(board, e => e.Name.Contains('@', StringComparison.Ordinal)); // email never leaks
    }

    [Fact]
    public async Task This_week_only_counts_levels_completed_this_week()
    {
        var oldTask = Choice(p1: 10);
        var newTask = Choice(p1: 7);
        var oldLevel = Level(oldTask);
        var newLevel = Level(newTask);
        var theme = Theme(oldLevel, newLevel);
        await api.SeedAsync(db => db.Themes.Add(theme));
        var (game, auth) = await api.SignInAsGuestAsync();

        await PlayAsync(game, oldLevel, oldTask, correctOnAttempt: 1);
        await PlayAsync(game, newLevel, newTask, correctOnAttempt: 1);
        await api.QueryAsync(db => db.LevelProgress
            .Where(p => p.LearnerId == auth.Account.Id && p.LevelId == oldLevel.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.LastCompletedAt, p => p.LastCompletedAt!.Value.AddDays(-40))));

        var allTime = await BoardAsync(game, $"themeId={theme.Id}");
        var thisWeek = await BoardAsync(game, $"themeId={theme.Id}&period=ThisWeek");

        Assert.Equal(17, allTime.Single().Score);
        Assert.Equal(7, thisWeek.Single().Score);
    }
}
