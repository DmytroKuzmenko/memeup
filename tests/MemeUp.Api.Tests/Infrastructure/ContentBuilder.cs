using MemeUp.Core.Content;

namespace MemeUp.Api.Tests.Infrastructure;

/// <summary>Builds a published Theme with Levels and Tasks for one test, so tests never share content.</summary>
public static class ContentBuilder
{
    public static Theme Theme(params Level[] levels)
    {
        var theme = new Theme { Name = $"Theme {Guid.NewGuid():N}", Status = PublishStatus.Published };
        for (var i = 0; i < levels.Length; i++)
        {
            levels[i].OrderIndex = i;
            theme.Levels.Add(levels[i]);
        }

        return theme;
    }

    public static Level Level(params TaskItem[] tasks) => Level(null, tasks);

    public static Level Level(int? timeLimitSec, params TaskItem[] tasks)
    {
        var level = new Level { Name = "Level", TimeLimitSec = timeLimitSec, Status = PublishStatus.Published };
        for (var i = 0; i < tasks.Length; i++)
        {
            tasks[i].OrderIndex = i;
            level.Tasks.Add(tasks[i]);
        }

        return level;
    }

    public static TaskItem Choice(string correct = "delay", string wrong = "platform", int p1 = 10, int p2 = 5, int p3 = 0)
    {
        var task = new TaskItem
        {
            Type = TaskType.TextChoice,
            HeaderText = "Was bedeutet „Verspätung“?",
            ExplanationText = "Verspätung = delay.",
            PointsAttempt1 = p1,
            PointsAttempt2 = p2,
            PointsAttempt3 = p3,
            Status = PublishStatus.Published,
        };
        task.Options.AddRange([new TaskOption { Label = correct, IsCorrect = true }, new TaskOption { Label = wrong }]);
        return task;
    }

    public static TaskItem GapFill(string answer = "Gleis", int p1 = 10)
    {
        var task = new TaskItem
        {
            Type = TaskType.GapFill,
            HeaderText = "Der Zug fährt von ___ 7.",
            PointsAttempt1 = p1,
            Status = PublishStatus.Published,
        };
        task.Options.Add(new TaskOption { Label = "___", CorrectAnswer = answer });
        return task;
    }

    public static TaskItem Matching(params (string Label, string Answer)[] pairs)
    {
        var task = new TaskItem
        {
            Type = TaskType.Matching,
            HeaderText = "Was passt zusammen?",
            PointsAttempt1 = 10,
            Status = PublishStatus.Published,
        };
        task.Options.AddRange(pairs.Select(p => new TaskOption { Label = p.Label, CorrectAnswer = p.Answer }));
        return task;
    }
}
