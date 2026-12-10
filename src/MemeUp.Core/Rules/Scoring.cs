using MemeUp.Core.Content;

namespace MemeUp.Core.Rules;

public static class Scoring
{
    /// <summary>Attempt 1 is always allowed; attempts 2 and 3 only when they award points.</summary>
    public static int MaxAttempts(TaskItem task)
    {
        ArgumentNullException.ThrowIfNull(task);
        return 1 + (task.PointsAttempt2 > 0 ? 1 : 0) + (task.PointsAttempt3 > 0 ? 1 : 0);
    }

    public static int PointsFor(TaskItem task, int attemptNumber)
    {
        ArgumentNullException.ThrowIfNull(task);
        return attemptNumber switch
        {
            1 => task.PointsAttempt1,
            2 => task.PointsAttempt2,
            3 => task.PointsAttempt3,
            _ => 0,
        };
    }

    /// <summary>The best possible score: every Task answered correctly on the first attempt.</summary>
    public static int MaxScore(IEnumerable<TaskItem> tasks) => tasks.Sum(t => t.PointsAttempt1);
}
