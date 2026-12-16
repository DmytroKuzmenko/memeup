using MemeUp.AI.Structured;
using MemeUp.Core.Memes;

namespace MemeUp.Core.Tests;

public sealed class CriticVerdictTests
{
    [Fact]
    public void A_rejection_must_name_problems() =>
        Assert.Contains("at least one problem", Assert.Single(StructuredOutput.Validate(new CriticVerdict(false, []))), StringComparison.Ordinal);

    [Fact]
    public void Targets_must_be_the_card_or_a_task()
    {
        var verdict = new CriticVerdict(false, [new CriticProblem("vibes", "meh", "fix")]);

        Assert.Contains(StructuredOutput.Validate(verdict), e => e.Contains("target must be", StringComparison.Ordinal));
    }

    [Fact]
    public void Feedback_is_grouped_by_what_it_concerns()
    {
        var verdict = new CriticVerdict(false, [new("card", "A", "a"), new("tasks[0]", "B", "b")]);

        Assert.True(verdict.ConcernsCard && verdict.ConcernsTasks);
        Assert.Equal("- card: A Fix: a", verdict.Feedback(p => p.Target == "card"));
    }
}
