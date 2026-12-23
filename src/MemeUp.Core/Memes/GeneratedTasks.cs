using System.ComponentModel;
using MemeUp.AI.Structured;
using MemeUp.Core.Content;
using MemeUp.Core.Rules;

namespace MemeUp.Core.Memes;

/// <summary>
/// Structured output of the task-generation prompt: draft Choice Tasks for one Meme. They stay drafts on the
/// Meme until a Curator approves them into a Level (Review Queue).
/// </summary>
public sealed record GeneratedTaskSet(
    [property: Description("3 to 5 tasks, using at least two different task types.")] IReadOnlyList<GeneratedTask> Tasks) : ISelfValidating
{
    public static readonly TaskType[] AllowedTypes = [TaskType.TextChoice, TaskType.GapFill, TaskType.Anagram, TaskType.Matching];

    public IEnumerable<string> Validate()
    {
        if (Tasks is not { Count: >= 3 and <= 5 })
        {
            yield return "tasks must contain 3 to 5 tasks.";
            yield break;
        }

        if (Tasks.Select(t => t.Type).Distinct().Count() < 2)
        {
            yield return "use at least two different task types.";
        }

        for (var i = 0; i < Tasks.Count; i++)
        {
            foreach (var error in Tasks[i].Validate())
            {
                yield return $"tasks[{i}] ({Tasks[i].Type}): {error}";
            }
        }
    }
}

public sealed record GeneratedTask(
    [property: Description("TextChoice, GapFill, Anagram or Matching.")] TaskType Type,
    [property: Description("The question shown to the learner, in German. For GapFill: the sentence with one ___ per gap.")] string Prompt,
    [property: Description("TextChoice: 3-4 answers, exactly one correct. GapFill: one option per ___ in order, label '___', correctAnswer filled. Anagram: one option whose label is the scrambled letters and correctAnswer the word. Matching: 2-4 options, label = German term, correctAnswer = its partner.")]
    IReadOnlyList<GeneratedOption> Options,
    [property: Description("One or two sentences shown after answering: why this answer, linked to the joke. In English, Ukrainian and simple German.")] LocalizedText Explanation)
{
    /// <summary>Generation-specific rules on top of <see cref="TaskValidator"/>, which every Task must pass.</summary>
    public IEnumerable<string> Validate()
    {
        if (!GeneratedTaskSet.AllowedTypes.Contains(Type))
        {
            yield return $"type must be one of {string.Join(", ", GeneratedTaskSet.AllowedTypes)}.";
            yield break;
        }

        if (string.IsNullOrWhiteSpace(Prompt))
        {
            yield return "prompt is required.";
        }

        if (Explanation is null)
        {
            yield return "explanation is required.";
        }
        else
        {
            foreach (var problem in Explanation.Validate("explanation"))
            {
                yield return problem;
            }
        }

        foreach (var (field, codes) in TaskValidator.Validate(ToTaskItem()))
        {
            yield return $"{field}: {string.Join(", ", codes)}";
        }

        var options = Options ?? [];
        switch (Type)
        {
            case TaskType.TextChoice when options.Count(o => o.IsCorrect) != 1:
                yield return "exactly one option must be correct.";
                break;
            case TaskType.TextChoice when options.Count is < 3 or > 4:
                yield return "use 3 or 4 options.";
                break;
            case TaskType.GapFill when CountGaps(Prompt) != options.Count:
                yield return $"the prompt has {CountGaps(Prompt)} ___ gap(s) but there are {options.Count} option(s); they must match.";
                break;
            case TaskType.Anagram:
                foreach (var o in options.Where(o => !IsScrambleOf(o.Label, o.CorrectAnswer)))
                {
                    yield return $"label '{o.Label}' must contain exactly the letters of '{o.CorrectAnswer}', in a different order.";
                }

                break;
            case TaskType.Matching when options.Select(o => o.CorrectAnswer?.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count() != options.Count:
                yield return "each matching partner must be different.";
                break;
        }
    }

    /// <summary>The Task as the game stores it. Points: full on the first attempt, less on later ones.</summary>
    public TaskItem ToTaskItem()
    {
        var task = new TaskItem
        {
            Type = Type,
            HeaderText = Prompt,
            ExplanationText = Explanation?.En,
            ExplanationTranslations = Explanation?.ToDictionary() is { } all ? new Dictionary<string, string>(all) : null,
            PointsAttempt1 = 10,
            PointsAttempt2 = 5,
            PointsAttempt3 = Type == TaskType.TextChoice ? 0 : 2, // a third guess among 3-4 options says little
            Status = PublishStatus.Draft,
        };
        task.Options.AddRange((Options ?? []).Select(o => new TaskOption
        {
            Label = o.Label ?? string.Empty,
            IsCorrect = o.IsCorrect,
            CorrectAnswer = string.IsNullOrWhiteSpace(o.CorrectAnswer) ? null : o.CorrectAnswer.Trim(),
        }));
        return task;
    }

    private static int CountGaps(string? prompt) =>
        System.Text.RegularExpressions.Regex.Count(prompt ?? string.Empty, "_{3,}");

    private static bool IsScrambleOf(string? label, string? answer)
    {
        static string Letters(string? s) => string.Concat((s ?? string.Empty).Where(c => !char.IsWhiteSpace(c))).ToUpperInvariant();
        var (l, a) = (Letters(label), Letters(answer));
        return a.Length > 1 && l != a && string.Concat(l.Order()) == string.Concat(a.Order());
    }
}

public sealed record GeneratedOption(
    [property: Description("Text shown to the learner.")] string Label,
    [property: Description("TextChoice only: whether this option is the correct answer. False otherwise.")] bool IsCorrect,
    [property: Description("GapFill, Anagram, Matching: the expected text. Null for TextChoice.")] string? CorrectAnswer);
