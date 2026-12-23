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
    [property: Description("3 to 5 choice tasks using at least two different types, then at most one free-answer task.")] IReadOnlyList<GeneratedTask> Tasks) : ISelfValidating
{
    public static readonly TaskType[] AllowedTypes =
        [TaskType.TextChoice, TaskType.GapFill, TaskType.Anagram, TaskType.Matching, TaskType.CaptionIt, TaskType.ExplainJoke];

    public IEnumerable<string> Validate()
    {
        var all = Tasks ?? [];
        var choice = all.Where(t => !t.Type.IsFreeAnswer()).ToList();
        if (choice.Count is < 3 or > 5)
        {
            yield return "tasks must contain 3 to 5 choice tasks.";
            yield break;
        }

        if (choice.Select(t => t.Type).Distinct().Count() < 2)
        {
            yield return "use at least two different choice task types.";
        }

        if (all.Count(t => t.Type.IsFreeAnswer()) > 1)
        {
            yield return "add at most one free-answer task (CaptionIt or ExplainJoke).";
        }

        for (var i = 0; i < all.Count; i++)
        {
            foreach (var error in all[i].Validate())
            {
                yield return $"tasks[{i}] ({all[i].Type}): {error}";
            }
        }
    }
}

public sealed record GeneratedTask(
    [property: Description("TextChoice, GapFill, Anagram, Matching, or for the free-answer task CaptionIt or ExplainJoke.")] TaskType Type,
    [property: Description("The question shown to the learner, in German. For GapFill: the sentence with one ___ per gap.")] string Prompt,
    [property: Description("TextChoice: 3-4 answers, exactly one correct. GapFill: one option per ___ in order, label '___', correctAnswer filled. Anagram: one option whose label is the scrambled letters and correctAnswer the word. Matching: 2-4 options, label = German term, correctAnswer = its partner. CaptionIt and ExplainJoke: no options.")]
    IReadOnlyList<GeneratedOption> Options,
    [property: Description("One or two sentences shown after answering: why this answer, linked to the joke. In English, Ukrainian and simple German.")] LocalizedText Explanation,
    [property: Description("CaptionIt and ExplainJoke only: what a passing answer must do, as 2-4 checkable points in English. Null otherwise.")] string? Rubric = null,
    [property: Description("CaptionIt and ExplainJoke only: one good answer in German. Null otherwise.")] string? ReferenceAnswer = null)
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
            case TaskType.CaptionIt or TaskType.ExplainJoke when string.IsNullOrWhiteSpace(ReferenceAnswer):
                yield return "referenceAnswer is required for free-answer tasks.";
                break;
            case TaskType.TextChoice or TaskType.GapFill or TaskType.Anagram or TaskType.Matching when Rubric is not null || ReferenceAnswer is not null:
                yield return "rubric and referenceAnswer are only for free-answer tasks; set them to null.";
                break;
            case TaskType.Matching when options.Select(o => o.CorrectAnswer?.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count() != options.Count:
                yield return "each matching partner must be different.";
                break;
        }
    }

    /// <summary>Writing takes longer than choosing.</summary>
    public const int FreeAnswerTimeLimitSec = 240;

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
            // A third guess among 3-4 options says little; a free answer gets one rewrite after its feedback.
            PointsAttempt3 = Type is TaskType.TextChoice || Type.IsFreeAnswer() ? 0 : 2,
            TimeLimitSec = Type.IsFreeAnswer() ? FreeAnswerTimeLimitSec : null,
            Rubric = Type.IsFreeAnswer() ? Rubric?.Trim() : null,
            ReferenceAnswer = Type.IsFreeAnswer() ? ReferenceAnswer?.Trim() : null,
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
