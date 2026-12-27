extern alias WorkerHost;

using System.Collections.Concurrent;
using MemeUp.Api.Features.Game;
using MemeUp.Api.Tests.Infrastructure;
using MemeUp.Core.Content;
using MemeUp.Core.Grading;
using MemeUp.Core.Persistence;
using WorkerHost::MemeUp.Worker;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;

namespace MemeUp.Api.Tests;

/// <summary>Cached grades live for 90 days: they can repeat a Learner's words and are not tied to an Account.</summary>
[Collection(ApiTestGroup.Name)]
public sealed class GradeCacheExpiryTests(ApiFactory api)
{
    private const int CaptionItIndex = 3; // the fourth draft task in ApiFactory.TasksReply
    private const string Answer = "Pünktlich? Das steht im Museum.";

    private async Task<(Guid LevelId, Guid TaskId)> GradedOnceAsync()
    {
        api.Grader.Reset();
        var (_, _, levelId) = await api.PlayableMemeAsync(CaptionItIndex);
        var (taskId, cached) = await AnswerAsync(levelId);
        Assert.False(cached);
        return (levelId, taskId);
    }

    private async Task<(Guid TaskId, bool Cached)> AnswerAsync(Guid levelId)
    {
        var (learner, _) = await api.SignInAsGuestAsync();
        var task = (await learner.StartOkAsync(levelId)).Task!;
        var result = await learner.SubmitOkAsync(task.Id, new SubmitAnswerRequest(task.AttemptToken, null, null, ExplanationLanguage.En, Answer));
        return (task.Id, result.Grade!.Cached);
    }

    private Task<int> SetAgeAsync(Guid taskId, TimeSpan age)
    {
        var createdAt = api.Clock.GetUtcNow() - age;
        return api.QueryAsync(db => db.GradeCache.Where(e => e.TaskId == taskId)
            .ExecuteUpdateAsync(s => s.SetProperty(e => e.CreatedAt, createdAt)));
    }

    private Task<int> CountAsync(Guid taskId) => api.QueryAsync(db => db.GradeCache.CountAsync(e => e.TaskId == taskId));

    private Task<int> CleanAsync() => api.QueryAsync(db => new GradeCacheCleanup(db, api.Clock).DeleteExpiredAsync(default));

    [Fact]
    public async Task A_grade_younger_than_90_days_is_served_and_kept()
    {
        var (levelId, taskId) = await GradedOnceAsync();
        await SetAgeAsync(taskId, TimeSpan.FromDays(90) - TimeSpan.FromSeconds(1));

        await CleanAsync();

        Assert.Equal(1, await CountAsync(taskId));
        Assert.True((await AnswerAsync(levelId)).Cached);
        Assert.Single(api.Grader.Calls);
    }

    [Fact]
    public async Task A_grade_of_90_days_is_deleted_and_the_answer_is_graded_and_cached_again()
    {
        var (levelId, taskId) = await GradedOnceAsync();
        await SetAgeAsync(taskId, TimeSpan.FromDays(90));

        Assert.True(await CleanAsync() >= 1);

        Assert.Equal(0, await CountAsync(taskId));
        Assert.False((await AnswerAsync(levelId)).Cached);
        Assert.True((await AnswerAsync(levelId)).Cached);
        Assert.Equal(2, api.Grader.Calls.Count);
    }

    [Fact]
    public async Task An_expired_grade_is_not_served_before_the_cleanup_and_the_new_grade_replaces_it()
    {
        var (levelId, taskId) = await GradedOnceAsync();
        await SetAgeAsync(taskId, TimeSpan.FromDays(90));
        api.Grader.Reset(_ => """{"score":70,"feedback":"A second look: still funny.","correction":null}""");

        Assert.False((await AnswerAsync(levelId)).Cached);

        var entry = await api.QueryAsync(db => db.GradeCache.AsNoTracking().SingleAsync(e => e.TaskId == taskId));
        Assert.Equal((70, "A second look: still funny.", 0), (entry.Score, entry.Feedback, entry.Hits));
        await CleanAsync();
        Assert.True((await AnswerAsync(levelId)).Cached);
        Assert.Single(api.Grader.Calls);
    }

    [Fact]
    public async Task Often_used_grades_expire_too()
    {
        var (levelId, taskId) = await GradedOnceAsync();
        await SetAgeAsync(taskId, TimeSpan.FromDays(89));
        Assert.True((await AnswerAsync(levelId)).Cached);

        await SetAgeAsync(taskId, TimeSpan.FromDays(90));
        await CleanAsync();

        Assert.Equal(0, await CountAsync(taskId));
    }

    [Fact]
    public async Task Repeated_and_simultaneous_cleanups_are_safe()
    {
        var (_, taskId) = await GradedOnceAsync();
        await SetAgeAsync(taskId, TimeSpan.FromDays(91));

        var deleted = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => CleanAsync()));

        Assert.True(deleted.Sum() >= 1);
        Assert.Equal(0, await CountAsync(taskId));
        Assert.Equal(0, await CleanAsync());
    }

    [Fact]
    public async Task The_worker_cleans_at_start_and_every_hour_and_survives_a_failure()
    {
        var (_, taskId) = await GradedOnceAsync();
        await SetAgeAsync(taskId, TimeSpan.FromDays(90));
        var failing = true;
        var clock = new FakeTimeProvider(api.Clock.GetUtcNow());
        var log = new ListLogger();
        await using var services = new ServiceCollection()
            .AddScoped(_ => failing ? throw new InvalidOperationException("database is down") : api.Services.CreateScope().ServiceProvider.GetRequiredService<MemeUpDbContext>())
            .AddSingleton<TimeProvider>(clock)
            .AddScoped<GradeCacheCleanup>()
            .BuildServiceProvider();
        using var worker = new GradeCacheCleanupWorker(services.GetRequiredService<IServiceScopeFactory>(), clock, log);

        await worker.StartAsync(default);
        await log.WaitForAsync("failed");
        Assert.Equal(1, await CountAsync(taskId));

        failing = false;
        clock.Advance(GradeCacheCleanupWorker.Interval);
        await log.WaitForAsync("Deleted");
        Assert.Equal(0, await CountAsync(taskId));

        await worker.StopAsync(default);
        Assert.True(worker.ExecuteTask!.IsCompletedSuccessfully);
    }

    private sealed class ListLogger : ILogger<GradeCacheCleanupWorker>
    {
        private readonly ConcurrentQueue<string> _messages = new();

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            _messages.Enqueue(formatter(state, exception));

        public async Task WaitForAsync(string text)
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            while (!_messages.Any(m => m.Contains(text, StringComparison.Ordinal)))
            {
                await Task.Delay(20, timeout.Token);
            }
        }
    }
}
