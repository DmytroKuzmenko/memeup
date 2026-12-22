using MemeUp.Core.Content;
using MemeUp.Core.Persistence;
using MemeUp.Core.Progress;
using MemeUp.Core.Rules;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace MemeUp.Api.Features.Game;

/// <summary>
/// Owns a Learner's run through a Level: locking, starting and replaying runs, and delivering the next Task.
/// Methods only stage changes; callers save, so one request is one transaction.
/// </summary>
internal sealed class LevelRunner(MemeUpDbContext db, TimeProvider clock, IOptions<GameOptions> options)
{
    private readonly GameOptions _options = options.Value;

    public Task<Level?> FindPublishedLevelAsync(Guid levelId, CancellationToken ct) =>
        db.Levels.FirstOrDefaultAsync(l => l.Id == levelId && l.Status == PublishStatus.Published, ct);

    public async Task<List<TaskItem>> LoadPublishedTasksAsync(Guid levelId, CancellationToken ct)
    {
        var tasks = await db.Tasks
            .Where(t => t.LevelId == levelId)
            .Where(PlayableTasks.Filter(db.Memes))
            .ToListAsync(ct);

        return [.. tasks.OrderBy(t => t.OrderIndex).ThenBy(t => t.CreatedAt)];
    }

    /// <summary>The Level's status for this Learner, including whether earlier Levels lock it.</summary>
    public async Task<LevelStatus> EffectiveStatusAsync(Level level, Guid learnerId, CancellationToken ct)
    {
        var siblings = await db.Levels.AsNoTracking()
            .Where(l => l.ThemeId == level.ThemeId && l.Status == PublishStatus.Published)
            .Select(l => new LevelLockInput(
                l.Id,
                l.OrderIndex,
                db.LevelProgress
                    .Where(p => p.LevelId == l.Id && p.LearnerId == learnerId)
                    .Select(p => (LevelStatus?)p.Status)
                    .FirstOrDefault() ?? LevelStatus.NotStarted))
            .ToListAsync(ct);

        return LevelLocking.Compute(siblings).GetValueOrDefault(level.Id, LevelStatus.NotStarted);
    }

    public Task<LevelProgress?> FindProgressAsync(Guid levelId, Guid learnerId, CancellationToken ct) =>
        db.LevelProgress.FirstOrDefaultAsync(p => p.LevelId == levelId && p.LearnerId == learnerId, ct);

    public Task<List<TaskProgress>> LoadTaskProgressAsync(Guid levelId, Guid learnerId, CancellationToken ct) =>
        db.TaskProgress.Where(p => p.LevelId == levelId && p.LearnerId == learnerId).ToListAsync(ct);

    public LevelProgress BeginFirstRun(Guid levelId, Guid learnerId, int maxScore)
    {
        var progress = new LevelProgress
        {
            LearnerId = learnerId,
            LevelId = levelId,
            Status = LevelStatus.InProgress,
            MaxScore = maxScore,
            RunsCount = 1,
        };
        db.LevelProgress.Add(progress);
        return progress;
    }

    /// <summary>Remaining replay cooldown, or null when the Level can be replayed now.</summary>
    public TimeSpan? ReplayCooldownRemaining(LevelProgress progress)
    {
        var now = clock.GetUtcNow();
        return progress.ReplayAvailableAt is { } availableAt && availableAt > now ? availableAt - now : null;
    }

    /// <summary>Clears the previous run's Task progress and open attempts, and starts a new run.</summary>
    public async Task BeginNewRunAsync(LevelProgress progress, List<TaskProgress> taskProgress, int maxScore, CancellationToken ct)
    {
        db.TaskProgress.RemoveRange(taskProgress);
        taskProgress.Clear();

        // Tokens from the previous run must not be submittable into the new one.
        var openAttempts = await db.TaskAttempts
            .Where(a => a.LevelId == progress.LevelId && a.LearnerId == progress.LearnerId && !a.IsFinalized)
            .ToListAsync(ct);
        openAttempts.ForEach(a => a.IsFinalized = true);

        progress.Status = LevelStatus.InProgress;
        progress.RunScore = 0;
        progress.MaxScore = maxScore;
        progress.ReplayAvailableAt = null;
        progress.RunsCount++;
    }

    /// <summary>
    /// Delivers the first unfinished Task with a fresh attempt, or completes the Level when none is left.
    /// </summary>
    public async Task<TaskDelivery> DeliverNextAsync(
        Level level, IReadOnlyList<TaskItem> tasks, LevelProgress progress, List<TaskProgress> taskProgress, CancellationToken ct)
    {
        var byTask = taskProgress.ToDictionary(p => p.TaskId);
        var next = tasks.FirstOrDefault(t => !(byTask.TryGetValue(t.Id, out var p) && p.IsCompleted));

        if (next is null)
        {
            CompleteRun(progress, tasks, taskProgress);
            return new TaskDelivery(level.Id, DeliveryStatus.LevelCompleted, null, Snapshot(tasks, taskProgress));
        }

        if (!byTask.TryGetValue(next.Id, out var current))
        {
            current = new TaskProgress { LearnerId = progress.LearnerId, LevelId = level.Id, TaskId = next.Id };
            db.TaskProgress.Add(current);
            taskProgress.Add(current);
        }

        // Re-requesting a Task replaces its open attempt; only one token per Task is ever valid.
        var stale = await db.TaskAttempts
            .Where(a => a.LearnerId == progress.LearnerId && a.TaskId == next.Id && !a.IsFinalized)
            .ToListAsync(ct);
        stale.ForEach(a => a.IsFinalized = true);

        var now = clock.GetUtcNow();
        var timeLimit = next.TimeLimitSec ?? level.TimeLimitSec;
        var attempt = new TaskAttempt
        {
            LearnerId = progress.LearnerId,
            LevelId = level.Id,
            TaskId = next.Id,
            AttemptNumber = current.AttemptsUsed + 1,
            StartedAt = now,
            ExpiresAt = timeLimit is > 0 ? now.AddSeconds(timeLimit.Value) + _options.TimerGrace : null,
        };
        db.TaskAttempts.Add(attempt);

        progress.Status = LevelStatus.InProgress;
        progress.MaxScore = Scoring.MaxScore(tasks);
        progress.RunScore = taskProgress.Sum(p => p.PointsEarned);

        var options = next.Options.Select(o => new GameTaskOption(o.Id, o.Label, o.ImageUrl)).ToArray();
        string[]? matchTargets = null;
        if (next.Type == TaskType.Matching)
        {
            matchTargets = [.. next.Options.Select(o => o.CorrectAnswer!).Distinct(StringComparer.OrdinalIgnoreCase)];
            Random.Shared.Shuffle(matchTargets);
        }

        // Anagram letters and gap order carry meaning; only the order of choices is shuffled.
        if (next.Type is TaskType.TextChoice or TaskType.ImageChoice or TaskType.Matching)
        {
            Random.Shared.Shuffle(options);
        }

        var attribution = next.MemeId is { } memeId
            ? await db.Memes.Where(m => m.Id == memeId).Select(m => m.Attribution).FirstOrDefaultAsync(ct)
            : null;

        var task = new GameTask(
            next.Id, next.Type, next.HeaderText, next.ImageUrl, next.ImageSourceUrl, next.MemeId, attribution, options, matchTargets,
            next.OrderIndex, timeLimit, attempt.AttemptNumber, attempt.Token);

        return new TaskDelivery(level.Id, DeliveryStatus.TaskReady, task, Snapshot(tasks, taskProgress));
    }

    /// <summary>Marks the run completed when every Task is done. Returns whether it did.</summary>
    public bool TryCompleteRun(LevelProgress progress, IReadOnlyList<TaskItem> tasks, IReadOnlyList<TaskProgress> taskProgress)
    {
        var done = taskProgress.Where(p => p.IsCompleted).Select(p => p.TaskId).ToHashSet();
        if (tasks.Count == 0 || !tasks.All(t => done.Contains(t.Id)))
        {
            progress.RunScore = taskProgress.Sum(p => p.PointsEarned);
            return false;
        }

        CompleteRun(progress, tasks, taskProgress);
        return true;
    }

    public static LevelRunProgress Snapshot(IReadOnlyList<TaskItem> tasks, IReadOnlyList<TaskProgress> taskProgress) =>
        new(
            CompletedTasks: taskProgress.Count(p => p.IsCompleted),
            TotalTasks: tasks.Count,
            Score: taskProgress.Sum(p => p.PointsEarned),
            MaxScore: Scoring.MaxScore(tasks));

    private void CompleteRun(LevelProgress progress, IReadOnlyList<TaskItem> tasks, IReadOnlyList<TaskProgress> taskProgress)
    {
        var now = clock.GetUtcNow();
        var score = taskProgress.Sum(p => p.PointsEarned);

        progress.Status = LevelStatus.Completed;
        progress.RunScore = score;
        progress.MaxScore = Scoring.MaxScore(tasks);
        progress.BestScore = Math.Max(progress.BestScore, score);
        progress.LastCompletedAt = now;
        progress.ReplayAvailableAt = now + _options.ReplayCooldown;
    }
}
