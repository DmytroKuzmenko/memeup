using MemeUp.Core.Content;
using MemeUp.Core.Rules;

namespace MemeUp.Core.Tests;

public sealed class TaskValidatorTests
{
    private static TaskItem Valid(TaskType type = TaskType.TextChoice)
    {
        var task = new TaskItem { Type = type, PointsAttempt1 = 10, PointsAttempt2 = 5, PointsAttempt3 = 2 };
        if (type.RequiresTextAnswer())
        {
            task.Options.AddRange([new TaskOption { Label = "Zug", CorrectAnswer = "train" }, new TaskOption { Label = "Gleis", CorrectAnswer = "platform" }]);
        }
        else
        {
            task.Options.AddRange([new TaskOption { Label = "a", IsCorrect = true, ImageUrl = "/media/a.png" }, new TaskOption { Label = "b", ImageUrl = "/media/b.png" }]);
        }

        return task;
    }

    [Theory]
    [InlineData(TaskType.TextChoice)]
    [InlineData(TaskType.ImageChoice)]
    [InlineData(TaskType.GapFill)]
    [InlineData(TaskType.Anagram)]
    [InlineData(TaskType.Matching)]
    public void A_complete_task_of_each_type_is_valid(TaskType type) =>
        Assert.Empty(TaskValidator.Validate(Valid(type)));

    [Fact]
    public void Choice_needs_a_correct_option()
    {
        var task = Valid();
        task.Options.ForEach(o => o.IsCorrect = false);

        Assert.Contains("AtLeastOneCorrect", TaskValidator.Validate(task)["options"]);
    }

    [Fact]
    public void Text_answers_need_expected_text()
    {
        var task = Valid(TaskType.GapFill);
        task.Options[0].CorrectAnswer = " ";

        Assert.Contains("CorrectAnswerRequired", TaskValidator.Validate(task)["options"]);
    }

    [Fact]
    public void Matching_needs_two_pairs()
    {
        var task = Valid(TaskType.Matching);
        task.Options.RemoveAt(1);

        Assert.Contains("AtLeastTwoPairs", TaskValidator.Validate(task)["options"]);
    }

    [Theory]
    [InlineData(0, 0, 0, "pointsAttempt1")]
    [InlineData(10, 12, 0, "points")]
    [InlineData(10, 0, 3, "points")]
    public void Points_must_start_positive_and_never_increase(int p1, int p2, int p3, string field)
    {
        var task = Valid();
        (task.PointsAttempt1, task.PointsAttempt2, task.PointsAttempt3) = (p1, p2, p3);

        Assert.True(TaskValidator.Validate(task).ContainsKey(field));
    }

    [Fact]
    public void Time_limit_has_sane_bounds()
    {
        var task = Valid();
        task.TimeLimitSec = 2;

        Assert.Contains("OutOfRange", TaskValidator.Validate(task)["timeLimitSec"]);
    }
}
