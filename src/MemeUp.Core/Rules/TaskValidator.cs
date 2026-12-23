using MemeUp.Core.Content;

namespace MemeUp.Core.Rules;

/// <summary>
/// Structural rules a Task must satisfy before it is saved, whoever authored it (Curator or Pipeline).
/// Returns errors keyed by field, empty when valid.
/// </summary>
public static class TaskValidator
{
    public const int MinTimeLimitSec = 5;
    public const int MaxTimeLimitSec = 600;
    public const int MaxRubricLength = 2000;
    public const int MaxReferenceAnswerLength = 1000;

    public static IReadOnlyDictionary<string, string[]> Validate(TaskItem task)
    {
        ArgumentNullException.ThrowIfNull(task);
        var errors = new Dictionary<string, List<string>>();
        void Add(string field, string code)
        {
            if (!errors.TryGetValue(field, out var list))
            {
                errors[field] = list = [];
            }

            list.Add(code);
        }

        if (task.PointsAttempt1 <= 0)
        {
            Add("pointsAttempt1", "MustBePositive");
        }

        if (task.PointsAttempt2 < 0 || task.PointsAttempt3 < 0)
        {
            Add("points", "MustNotBeNegative");
        }

        // Later attempts never earn more than earlier ones.
        if ((task.PointsAttempt2 > 0 && task.PointsAttempt2 > task.PointsAttempt1)
            || (task.PointsAttempt3 > 0 && task.PointsAttempt3 > Math.Max(task.PointsAttempt2, 0))
            || (task.PointsAttempt3 > 0 && task.PointsAttempt2 <= 0))
        {
            Add("points", "MustNotIncreaseWithAttempts");
        }

        if (task.TimeLimitSec is { } limit && (limit < MinTimeLimitSec || limit > MaxTimeLimitSec))
        {
            Add("timeLimitSec", "OutOfRange");
        }

        if (task.Options.Any(o => string.IsNullOrWhiteSpace(o.Label)))
        {
            Add("options", "LabelRequired");
        }

        if (task.Options.Select(o => o.Id).Distinct().Count() != task.Options.Count)
        {
            Add("options", "DuplicateId");
        }

        switch (task.Type)
        {
            case TaskType.TextChoice or TaskType.ImageChoice:
                if (task.Options.Count < 2)
                {
                    Add("options", "AtLeastTwoOptions");
                }

                if (!task.Options.Any(o => o.IsCorrect))
                {
                    Add("options", "AtLeastOneCorrect");
                }

                if (task.Type == TaskType.ImageChoice && task.Options.Any(o => string.IsNullOrWhiteSpace(o.ImageUrl)))
                {
                    Add("options", "ImageRequired");
                }

                break;

            case TaskType.Anagram or TaskType.GapFill or TaskType.Matching:
                var minOptions = task.Type == TaskType.Matching ? 2 : 1;
                if (task.Options.Count < minOptions)
                {
                    Add("options", task.Type == TaskType.Matching ? "AtLeastTwoPairs" : "AtLeastOneAnswer");
                }

                if (task.Options.Any(o => string.IsNullOrWhiteSpace(o.CorrectAnswer)))
                {
                    Add("options", "CorrectAnswerRequired");
                }

                break;

            case TaskType.CaptionIt or TaskType.ExplainJoke:
                if (task.Options.Count > 0)
                {
                    Add("options", "NotAllowedForFreeAnswer");
                }

                if (string.IsNullOrWhiteSpace(task.Rubric))
                {
                    Add("rubric", "Required");
                }
                else if (task.Rubric.Length > MaxRubricLength)
                {
                    Add("rubric", "TooLong");
                }

                if (task.ReferenceAnswer is { Length: > MaxReferenceAnswerLength })
                {
                    Add("referenceAnswer", "TooLong");
                }

                break;
        }

        return errors.ToDictionary(e => e.Key, e => e.Value.ToArray());
    }
}
