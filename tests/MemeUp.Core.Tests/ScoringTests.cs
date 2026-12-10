using MemeUp.Core.Content;
using MemeUp.Core.Rules;

namespace MemeUp.Core.Tests;

public sealed class ScoringTests
{
    [Theory]
    [InlineData(10, 0, 0, 1)]
    [InlineData(10, 5, 0, 2)]
    [InlineData(10, 5, 2, 3)]
    [InlineData(10, 0, 2, 2)]
    public void Max_attempts_counts_only_attempts_that_award_points(int p1, int p2, int p3, int expected)
    {
        var task = new TaskItem { PointsAttempt1 = p1, PointsAttempt2 = p2, PointsAttempt3 = p3 };

        Assert.Equal(expected, Scoring.MaxAttempts(task));
    }

    [Fact]
    public void Points_depend_on_attempt_number()
    {
        var task = new TaskItem { PointsAttempt1 = 10, PointsAttempt2 = 5, PointsAttempt3 = 2 };

        Assert.Equal(10, Scoring.PointsFor(task, 1));
        Assert.Equal(5, Scoring.PointsFor(task, 2));
        Assert.Equal(2, Scoring.PointsFor(task, 3));
        Assert.Equal(0, Scoring.PointsFor(task, 4));
    }

    [Fact]
    public void Max_score_is_first_attempt_points_of_all_tasks()
    {
        var tasks = new[] { new TaskItem { PointsAttempt1 = 10 }, new TaskItem { PointsAttempt1 = 7 } };

        Assert.Equal(17, Scoring.MaxScore(tasks));
    }
}
