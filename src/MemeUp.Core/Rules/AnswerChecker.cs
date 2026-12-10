using System.Text;
using MemeUp.Core.Content;

namespace MemeUp.Core.Rules;

public sealed record TextAnswer(Guid OptionId, string? Text);

public sealed record Answer(IReadOnlyCollection<Guid> SelectedOptionIds, IReadOnlyCollection<TextAnswer> TextAnswers)
{
    public static Answer Choice(params Guid[] optionIds) => new(optionIds, []);
    public static Answer Text(params TextAnswer[] answers) => new([], answers);
}

public sealed record AnswerCheck(bool IsValid, bool IsCorrect, string? Error)
{
    public static AnswerCheck Correct { get; } = new(true, true, null);
    public static AnswerCheck Incorrect { get; } = new(true, false, null);
    public static AnswerCheck Invalid(string error) => new(false, false, error);
}

/// <summary>Checks a Learner's Answer to a Choice Task. Pure: no I/O, no clock.</summary>
public static class AnswerChecker
{
    public static AnswerCheck Check(TaskItem task, Answer answer)
    {
        ArgumentNullException.ThrowIfNull(task);
        ArgumentNullException.ThrowIfNull(answer);

        return task.Type.RequiresTextAnswer()
            ? CheckText(task, answer.TextAnswers)
            : CheckChoice(task, answer.SelectedOptionIds);
    }

    private static AnswerCheck CheckChoice(TaskItem task, IReadOnlyCollection<Guid> selectedOptionIds)
    {
        var selected = selectedOptionIds.Where(id => id != Guid.Empty).ToHashSet();
        if (selected.Count == 0)
        {
            return AnswerCheck.Invalid("Select at least one option.");
        }

        var optionIds = task.Options.Select(o => o.Id).ToHashSet();
        if (!selected.IsSubsetOf(optionIds))
        {
            return AnswerCheck.Invalid("Selected option does not belong to this task.");
        }

        var correct = task.Options.Where(o => o.IsCorrect).Select(o => o.Id).ToHashSet();
        if (correct.Count == 0)
        {
            return AnswerCheck.Invalid("Task is misconfigured: it has no correct option.");
        }

        return selected.SetEquals(correct) ? AnswerCheck.Correct : AnswerCheck.Incorrect;
    }

    private static AnswerCheck CheckText(TaskItem task, IReadOnlyCollection<TextAnswer> textAnswers)
    {
        // Last answer per option wins, so a client resubmitting a field does not count twice.
        var answers = textAnswers
            .Where(a => a.OptionId != Guid.Empty)
            .GroupBy(a => a.OptionId)
            .ToDictionary(g => g.Key, g => g.Last().Text);

        if (answers.Count == 0 || answers.Values.Any(string.IsNullOrWhiteSpace))
        {
            return AnswerCheck.Invalid("Enter an answer for every field.");
        }

        var options = task.Options.ToDictionary(o => o.Id);
        if (answers.Keys.Any(id => !options.ContainsKey(id)))
        {
            return AnswerCheck.Invalid("Answer refers to an option that does not belong to this task.");
        }

        var expected = task.Options
            .Where(o => !string.IsNullOrWhiteSpace(o.CorrectAnswer))
            .ToDictionary(o => o.Id, o => o.CorrectAnswer!);

        if (expected.Count == 0)
        {
            return AnswerCheck.Invalid("Task is misconfigured: it has no expected answers.");
        }

        var ignoreInnerWhitespace = task.Type == TaskType.Anagram;
        var isCorrect = answers.Count == expected.Count
            && expected.All(e => answers.TryGetValue(e.Key, out var given)
                && string.Equals(
                    Normalize(given, ignoreInnerWhitespace),
                    Normalize(e.Value, ignoreInnerWhitespace),
                    StringComparison.OrdinalIgnoreCase));

        return isCorrect ? AnswerCheck.Correct : AnswerCheck.Incorrect;
    }

    /// <summary>
    /// NFC so that "ü" typed as u + combining diaeresis (common on mobile keyboards) matches the precomposed form.
    /// </summary>
    private static string Normalize(string? value, bool ignoreInnerWhitespace)
    {
        var text = (value ?? string.Empty).Trim().Normalize(NormalizationForm.FormC);
        return ignoreInnerWhitespace
            ? string.Concat(text.Where(c => !char.IsWhiteSpace(c)))
            : text;
    }
}
