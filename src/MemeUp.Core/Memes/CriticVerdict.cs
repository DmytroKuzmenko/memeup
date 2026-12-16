using System.ComponentModel;
using MemeUp.AI.Structured;

namespace MemeUp.Core.Memes;

/// <summary>Structured output of the critic prompt (#20).</summary>
public sealed record CriticVerdict(
    [property: Description("True when a careful editor would publish the card and tasks unchanged.")] bool Approve,
    [property: Description("Concrete problems; empty when approved.")] IReadOnlyList<CriticProblem> Problems) : ISelfValidating
{
    public IEnumerable<string> Validate()
    {
        if (!Approve && Problems is not { Count: > 0 })
        {
            yield return "list at least one problem when not approving.";
        }

        foreach (var p in Problems ?? [])
        {
            if (p.Target != "card" && !(p.Target?.StartsWith("tasks[", StringComparison.Ordinal) ?? false))
            {
                yield return $"target must be \"card\" or \"tasks[i]\" (got '{p.Target}').";
            }
        }
    }

    public bool ConcernsCard => Problems.Any(p => p.Target == "card");

    public bool ConcernsTasks => Problems.Any(p => p.Target.StartsWith("tasks[", StringComparison.Ordinal));

    /// <summary>The problems as feedback for a rewrite.</summary>
    public string Feedback(Func<CriticProblem, bool> which) =>
        string.Join("\n", Problems.Where(which).Select(p => $"- {p.Target}: {p.Issue} Fix: {p.Fix}"));
}

public sealed record CriticProblem(
    [property: Description("\"card\" or \"tasks[i]\" (0-based index).")] string Target,
    [property: Description("What is wrong, one sentence.")] string Issue,
    [property: Description("How to fix it, one sentence.")] string Fix);
