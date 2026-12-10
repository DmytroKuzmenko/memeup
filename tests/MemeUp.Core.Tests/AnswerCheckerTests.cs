using MemeUp.Core.Content;
using MemeUp.Core.Rules;

namespace MemeUp.Core.Tests;

public sealed class AnswerCheckerTests
{
    private static TaskItem ChoiceTask(out Guid correct, out Guid wrong)
    {
        var task = new TaskItem { Type = TaskType.TextChoice };
        var c = new TaskOption { Label = "delay", IsCorrect = true };
        var w = new TaskOption { Label = "platform" };
        task.Options.AddRange([c, w]);
        (correct, wrong) = (c.Id, w.Id);
        return task;
    }

    private static TaskItem TextTask(TaskType type, string expected, out Guid optionId)
    {
        var task = new TaskItem { Type = type };
        var option = new TaskOption { Label = "___", CorrectAnswer = expected };
        task.Options.Add(option);
        optionId = option.Id;
        return task;
    }

    [Fact]
    public void Choice_is_correct_only_for_the_exact_set_of_correct_options()
    {
        var task = ChoiceTask(out var correct, out var wrong);

        Assert.True(AnswerChecker.Check(task, Answer.Choice(correct)).IsCorrect);
        Assert.False(AnswerChecker.Check(task, Answer.Choice(wrong)).IsCorrect);
        Assert.False(AnswerChecker.Check(task, Answer.Choice(correct, wrong)).IsCorrect);
    }

    [Fact]
    public void Choice_without_selection_is_invalid()
    {
        var task = ChoiceTask(out _, out _);

        Assert.False(AnswerChecker.Check(task, Answer.Choice()).IsValid);
    }

    [Fact]
    public void Choice_with_foreign_option_is_invalid()
    {
        var task = ChoiceTask(out _, out _);

        Assert.False(AnswerChecker.Check(task, Answer.Choice(Guid.NewGuid())).IsValid);
    }

    [Fact]
    public void Task_without_correct_option_is_reported_as_misconfigured()
    {
        var task = new TaskItem { Type = TaskType.TextChoice };
        var option = new TaskOption { Label = "a" };
        task.Options.Add(option);

        var check = AnswerChecker.Check(task, Answer.Choice(option.Id));

        Assert.False(check.IsValid);
        Assert.Contains("misconfigured", check.Error, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Verspätung")]
    [InlineData("  verspätung ")]
    [InlineData("VERSPÄTUNG")]
    [InlineData("Verspätung")] // "ä" typed as a + combining diaeresis
    public void GapFill_ignores_case_outer_whitespace_and_unicode_composition(string given)
    {
        var task = TextTask(TaskType.GapFill, "Verspätung", out var optionId);

        Assert.True(AnswerChecker.Check(task, Answer.Text(new TextAnswer(optionId, given))).IsCorrect);
    }

    [Fact]
    public void GapFill_does_not_ignore_inner_whitespace()
    {
        var task = TextTask(TaskType.GapFill, "Verspätung", out var optionId);

        Assert.False(AnswerChecker.Check(task, Answer.Text(new TextAnswer(optionId, "Ver spätung"))).IsCorrect);
    }

    [Fact]
    public void Anagram_ignores_inner_whitespace()
    {
        var task = TextTask(TaskType.Anagram, "Gleis", out var optionId);

        Assert.True(AnswerChecker.Check(task, Answer.Text(new TextAnswer(optionId, "G l e i s"))).IsCorrect);
    }

    [Fact]
    public void Text_answer_must_not_be_blank()
    {
        var task = TextTask(TaskType.GapFill, "Gleis", out var optionId);

        Assert.False(AnswerChecker.Check(task, Answer.Text(new TextAnswer(optionId, "  "))).IsValid);
    }

    [Fact]
    public void Matching_requires_every_pair()
    {
        var task = new TaskItem { Type = TaskType.Matching };
        var zug = new TaskOption { Label = "Zug", CorrectAnswer = "train" };
        var gleis = new TaskOption { Label = "Gleis", CorrectAnswer = "platform" };
        task.Options.AddRange([zug, gleis]);

        Assert.False(AnswerChecker.Check(task, Answer.Text(new TextAnswer(zug.Id, "train"))).IsCorrect);
        Assert.True(AnswerChecker.Check(task, Answer.Text(
            new TextAnswer(zug.Id, "train"), new TextAnswer(gleis.Id, "Platform"))).IsCorrect);
    }

    [Fact]
    public void Last_answer_for_the_same_option_wins()
    {
        var task = TextTask(TaskType.GapFill, "Gleis", out var optionId);

        var check = AnswerChecker.Check(task, Answer.Text(new TextAnswer(optionId, "Zug"), new TextAnswer(optionId, "Gleis")));

        Assert.True(check.IsCorrect);
    }
}
