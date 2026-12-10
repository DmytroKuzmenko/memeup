using System.Net;
using System.Net.Http.Json;
using MemeUp.Api.Features.Game;
using MemeUp.Api.Tests.Infrastructure;
using MemeUp.Core.Progress;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using static MemeUp.Api.Tests.Infrastructure.ContentBuilder;

namespace MemeUp.Api.Tests;

[Collection(ApiTestGroup.Name)]
public sealed class GameFlowTests(ApiFactory api)
{
    private async Task<GameClient> NewLearnerAsync() => (await api.SignInAsGuestAsync()).Game;

    [Fact]
    public async Task Game_endpoints_require_authentication()
    {
        var response = await api.CreateClient().GetAsync("/api/game/themes");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Correct_answers_complete_the_level_with_max_score()
    {
        var choice = Choice();
        var gap = GapFill();
        var level = Level(choice, gap);
        await api.SeedAsync(db => db.Themes.Add(Theme(level)));
        var game = await NewLearnerAsync();

        var first = await game.StartOkAsync(level.Id);
        Assert.Equal(DeliveryStatus.TaskReady, first.Status);
        Assert.Equal(choice.Id, first.Task!.Id);
        var r1 = await game.AnswerCorrectlyAsync(first.Task, choice);

        var second = await GameClient.ReadAsync<TaskDelivery>(await game.NextAsync(level.Id));
        Assert.Equal(gap.Id, second.Task!.Id);
        var r2 = await game.AnswerCorrectlyAsync(second.Task, gap);

        Assert.Equal((AttemptOutcome.Correct, 10, false), (r1.Outcome, r1.PointsEarned, r1.LevelCompleted));
        Assert.True(r2.LevelCompleted);
        Assert.Equal(new LevelRunProgress(2, 2, 20, 20), r2.Progress);

        var done = await GameClient.ReadAsync<TaskDelivery>(await game.NextAsync(level.Id));
        Assert.Equal(DeliveryStatus.LevelCompleted, done.Status);
    }

    [Fact]
    public async Task Wrong_answers_use_up_attempts_and_then_reveal_the_explanation()
    {
        var choice = Choice(p1: 10, p2: 5, p3: 0); // two attempts
        var level = Level(choice, GapFill());
        await api.SeedAsync(db => db.Themes.Add(Theme(level)));
        var game = await NewLearnerAsync();

        var first = await game.StartOkAsync(level.Id);
        var miss1 = await game.SubmitOkAsync(choice.Id, GameClient.WrongChoice(first.Task!, choice));

        Assert.Equal((AttemptOutcome.Incorrect, 1, false), (miss1.Outcome, miss1.AttemptsLeft, miss1.TaskCompleted));
        Assert.Null(miss1.ExplanationText);

        var retry = await GameClient.ReadAsync<TaskDelivery>(await game.NextAsync(level.Id));
        Assert.Equal((choice.Id, 2), (retry.Task!.Id, retry.Task.AttemptNumber));

        var miss2 = await game.SubmitOkAsync(choice.Id, GameClient.WrongChoice(retry.Task, choice));

        Assert.True(miss2.TaskCompleted);
        Assert.Equal(0, miss2.PointsEarned);
        Assert.Equal("Verspätung = delay.", miss2.ExplanationText);
    }

    [Fact]
    public async Task Second_attempt_earns_second_attempt_points()
    {
        var choice = Choice(p1: 10, p2: 5);
        var level = Level(choice);
        await api.SeedAsync(db => db.Themes.Add(Theme(level)));
        var game = await NewLearnerAsync();

        var first = await game.StartOkAsync(level.Id);
        await game.SubmitOkAsync(choice.Id, GameClient.WrongChoice(first.Task!, choice));
        var retry = await GameClient.ReadAsync<TaskDelivery>(await game.NextAsync(level.Id));
        var hit = await game.AnswerCorrectlyAsync(retry.Task!, choice);

        Assert.Equal((AttemptOutcome.Correct, 5, true), (hit.Outcome, hit.PointsEarned, hit.LevelCompleted));
    }

    [Fact]
    public async Task Answer_after_the_time_limit_is_a_timeout_even_if_correct()
    {
        var choice = Choice(p1: 10, p2: 0);
        var level = Level(timeLimitSec: 30, choice);
        await api.SeedAsync(db => db.Themes.Add(Theme(level)));
        var game = await NewLearnerAsync();

        var delivery = await game.StartOkAsync(level.Id);
        api.Clock.Advance(TimeSpan.FromSeconds(30) + TimeSpan.FromSeconds(6)); // limit + grace + 1s
        var result = await game.AnswerCorrectlyAsync(delivery.Task!, choice);

        Assert.Equal((AttemptOutcome.Timeout, 0, true), (result.Outcome, result.PointsEarned, result.TaskCompleted));
    }

    [Fact]
    public async Task An_attempt_token_can_only_be_submitted_once()
    {
        var choice = Choice();
        var level = Level(choice, GapFill());
        await api.SeedAsync(db => db.Themes.Add(Theme(level)));
        var game = await NewLearnerAsync();

        var delivery = await game.StartOkAsync(level.Id);
        var request = GameClient.CorrectAnswer(delivery.Task!, choice);
        await game.SubmitOkAsync(choice.Id, request);

        var again = await game.SubmitAsync(choice.Id, request);

        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        Assert.EndsWith("attempt-finalized", (await again.Content.ReadFromJsonAsync<ProblemDetails>())!.Type, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Another_learner_cannot_submit_my_attempt()
    {
        var choice = Choice();
        var level = Level(choice);
        await api.SeedAsync(db => db.Themes.Add(Theme(level)));

        var delivery = await (await NewLearnerAsync()).StartOkAsync(level.Id);
        var intruder = await NewLearnerAsync();
        var response = await intruder.SubmitAsync(choice.Id, GameClient.CorrectAnswer(delivery.Task!, choice));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Invalid_answer_is_rejected_without_using_an_attempt()
    {
        var choice = Choice();
        var level = Level(choice);
        await api.SeedAsync(db => db.Themes.Add(Theme(level)));
        var game = await NewLearnerAsync();

        var delivery = await game.StartOkAsync(level.Id);
        var response = await game.SubmitAsync(choice.Id, new SubmitAnswerRequest(delivery.Task!.AttemptToken, [], null));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        var ok = await game.AnswerCorrectlyAsync(delivery.Task, choice);
        Assert.Equal(1, ok.AttemptNumber);
    }

    [Fact]
    public async Task Later_levels_are_locked_until_the_previous_one_is_completed()
    {
        var firstTask = Choice();
        var first = Level(firstTask);
        var second = Level(Choice());
        var theme = Theme(first, second);
        await api.SeedAsync(db => db.Themes.Add(theme));
        var game = await NewLearnerAsync();

        var locked = await game.StartAsync(second.Id);
        Assert.Equal(HttpStatusCode.Forbidden, locked.StatusCode);
        Assert.Equal([LevelStatus.NotStarted, LevelStatus.Locked], (await game.LevelsAsync(theme.Id)).Select(l => l.Status));

        var delivery = await game.StartOkAsync(first.Id);
        await game.AnswerCorrectlyAsync(delivery.Task!, firstTask);

        Assert.Equal([LevelStatus.Completed, LevelStatus.NotStarted], (await game.LevelsAsync(theme.Id)).Select(l => l.Status));
        Assert.Equal(HttpStatusCode.OK, (await game.StartAsync(second.Id)).StatusCode);
    }

    [Fact]
    public async Task Replay_respects_cooldown_and_keeps_best_score()
    {
        var choice = Choice(p1: 10, p2: 5);
        var level = Level(choice);
        await api.SeedAsync(db => db.Themes.Add(Theme(level)));
        var (game, auth) = await api.SignInAsGuestAsync();
        var learnerId = auth.Account.Id;

        var run1 = await game.StartOkAsync(level.Id);
        await game.AnswerCorrectlyAsync(run1.Task!, choice);

        var tooSoon = await game.ReplayAsync(level.Id);
        Assert.Equal(HttpStatusCode.TooManyRequests, tooSoon.StatusCode);
        Assert.NotNull(tooSoon.Headers.RetryAfter);

        api.Clock.Advance(TimeSpan.FromSeconds(31));
        var run2 = await GameClient.ReadAsync<TaskDelivery>(await game.ReplayAsync(level.Id));
        Assert.Equal((DeliveryStatus.TaskReady, 1), (run2.Status, run2.Task!.AttemptNumber));

        await game.SubmitOkAsync(choice.Id, GameClient.WrongChoice(run2.Task, choice));
        var retry = await GameClient.ReadAsync<TaskDelivery>(await game.NextAsync(level.Id));
        await game.AnswerCorrectlyAsync(retry.Task!, choice);

        var progress = await api.QueryAsync(db => db.LevelProgress.SingleAsync(p => p.LevelId == level.Id && p.LearnerId == learnerId));
        Assert.Equal((2, 5, 10), (progress.RunsCount, progress.RunScore, progress.BestScore));
    }

    [Fact]
    public async Task Replay_invalidates_attempt_tokens_from_the_previous_run()
    {
        var choice = Choice();
        var gap = GapFill();
        var level = Level(choice, gap);
        await api.SeedAsync(db => db.Themes.Add(Theme(level)));
        var game = await NewLearnerAsync();

        var d1 = await game.StartOkAsync(level.Id);
        await game.AnswerCorrectlyAsync(d1.Task!, choice);
        var d2 = await GameClient.ReadAsync<TaskDelivery>(await game.NextAsync(level.Id));
        await game.AnswerCorrectlyAsync(d2.Task!, gap);

        api.Clock.Advance(TimeSpan.FromMinutes(1));
        var replay = await GameClient.ReadAsync<TaskDelivery>(await game.ReplayAsync(level.Id));
        var refreshed = await GameClient.ReadAsync<TaskDelivery>(await game.NextAsync(level.Id));

        var stale = await game.SubmitAsync(choice.Id, GameClient.CorrectAnswer(replay.Task!, choice));
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        Assert.Equal(AttemptOutcome.Correct, (await game.AnswerCorrectlyAsync(refreshed.Task!, choice)).Outcome);
    }

    [Fact]
    public async Task Theme_summary_reflects_completed_levels_and_best_score()
    {
        var task = Choice(p1: 10);
        var theme = Theme(Level(task), Level(Choice(p1: 7)));
        await api.SeedAsync(db => db.Themes.Add(theme));
        var game = await NewLearnerAsync();

        var delivery = await game.StartOkAsync(theme.Levels[0].Id);
        await game.AnswerCorrectlyAsync(delivery.Task!, task);

        var themes = await GameClient.ReadAsync<List<ThemeSummary>>(await game.Http.GetAsync("/api/game/themes"));
        var summary = themes.Single(t => t.Id == theme.Id);

        Assert.Equal((1, 2, 10, 17, false), (summary.LevelsCompleted, summary.TotalLevels, summary.Score, summary.MaxScore, summary.IsCompleted));
    }

    [Fact]
    public async Task Matching_exposes_the_targets_but_not_the_pairs()
    {
        var matching = Matching(("Zug", "train"), ("Gleis", "platform"), ("Fahrkarte", "ticket"));
        var level = Level(matching);
        await api.SeedAsync(db => db.Themes.Add(Theme(level)));
        var game = await NewLearnerAsync();

        var response = await game.StartAsync(level.Id);
        var json = await response.Content.ReadAsStringAsync();
        var delivery = await GameClient.ReadAsync<TaskDelivery>(response);

        Assert.Equal(["platform", "ticket", "train"], delivery.Task!.MatchTargets!.Order());
        Assert.DoesNotContain("correctAnswer", json, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(AttemptOutcome.Correct, (await game.AnswerCorrectlyAsync(delivery.Task, matching)).Outcome);
    }

    [Fact]
    public async Task An_empty_answer_when_the_visible_timer_runs_out_is_a_timeout_not_an_error()
    {
        var choice = Choice(p1: 10, p2: 0);
        var level = Level(timeLimitSec: 30, choice);
        await api.SeedAsync(db => db.Themes.Add(Theme(level)));
        var game = await NewLearnerAsync();

        var delivery = await game.StartOkAsync(level.Id);
        var early = await game.SubmitAsync(choice.Id, new SubmitAnswerRequest(delivery.Task!.AttemptToken, [], null));
        api.Clock.Advance(TimeSpan.FromSeconds(30)); // limit reached, still inside the grace period
        var atDeadline = await game.SubmitOkAsync(choice.Id, new SubmitAnswerRequest(delivery.Task.AttemptToken, [], null));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, early.StatusCode);
        Assert.Equal(AttemptOutcome.Timeout, atDeadline.Outcome);
    }
}
