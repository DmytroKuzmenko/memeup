using MemeUp.AI.Structured;
using MemeUp.Core.Content;
using MemeUp.Core.Memes;
using MemeUp.Core.Rules;

namespace MemeUp.Core.Tests;

public sealed class GeneratedTaskTests
{
    private static GeneratedTask Choice() => new(TaskType.TextChoice, "Was bedeutet „pünktlich“?",
        [new("on time", true, null), new("late", false, null), new("crowded", false, null)], Explain("The joke is that trains are rarely on time."));

    private static GeneratedTask Gap() => new(TaskType.GapFill, "Der Zug kommt ___.",
        [new("___", false, "pünktlich")], Explain("Pünktlich means on time."));

    private static GeneratedTask Anagram() => new(TaskType.Anagram, "Bilde das Wort:",
        [new("L I C H T P Ü N K", false, "pünktlich")], Explain("Pünktlich is the punchline word."));

    private static GeneratedTask Matching() => new(TaskType.Matching, "Was passt zusammen?",
        [new("Zug", false, "train"), new("Verspätung", false, "delay")], Explain("Both words appear in the meme."));

    internal static LocalizedText Explain(string en) => new(en, "Пояснення українською.", "Eine Erklärung auf Deutsch.");

    public static GeneratedTaskSet ValidSet() => new([Choice(), Gap(), Anagram(), Matching()]);

    [Fact]
    public void A_well_formed_set_is_valid() => Assert.Empty(StructuredOutput.Validate(ValidSet()));

    [Fact]
    public void Every_generated_task_is_playable_with_its_own_correct_answer()
    {
        foreach (var generated in ValidSet().Tasks)
        {
            var task = generated.ToTaskItem();
            var answer = generated.Type.RequiresTextAnswer()
                ? Answer.Text([.. task.Options.Select(o => new TextAnswer(o.Id, o.CorrectAnswer))])
                : Answer.Choice([.. task.Options.Where(o => o.IsCorrect).Select(o => o.Id)]);

            Assert.Empty(TaskValidator.Validate(task));
            Assert.True(AnswerChecker.Check(task, answer).IsCorrect, $"{generated.Type} is not solvable");
        }
    }

    [Theory]
    [MemberData(nameof(BrokenTasks))]
    public void Broken_tasks_are_reported_with_their_index(GeneratedTask broken, string expected)
    {
        var set = new GeneratedTaskSet([Choice(), Gap(), broken]);

        var errors = StructuredOutput.Validate(set);

        Assert.Contains(errors, e => e.StartsWith("tasks[2]", StringComparison.Ordinal) && e.Contains(expected, StringComparison.Ordinal));
    }

    public static TheoryData<GeneratedTask, string> BrokenTasks() => new()
    {
        { Choice() with { Options = [new("a", true, null), new("b", true, null), new("c", false, null)] }, "exactly one option" },
        { Gap() with { Prompt = "Der ___ kommt ___." }, "2 ___ gap(s) but there are 1" },
        { Anagram() with { Options = [new("P Ü N K T", false, "pünktlich")] }, "exactly the letters" },
        { Anagram() with { Options = [new("PÜNKTLICH", false, "pünktlich")] }, "different order" },
        { Matching() with { Options = [new("Zug", false, "train"), new("Bahn", false, "train")] }, "must be different" },
        { Choice() with { Type = TaskType.ImageChoice }, "type must be one of" },
    };

    [Fact]
    public void A_set_needs_three_to_five_tasks_of_at_least_two_types()
    {
        Assert.Contains(StructuredOutput.Validate(new GeneratedTaskSet([Choice(), Gap()])), e => e.Contains("3 to 5", StringComparison.Ordinal));
        Assert.Contains(StructuredOutput.Validate(new GeneratedTaskSet([Choice(), Choice(), Choice()])), e => e.Contains("two different", StringComparison.Ordinal));
    }
}
