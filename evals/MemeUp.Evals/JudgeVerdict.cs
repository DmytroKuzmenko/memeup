using System.ComponentModel;
using MemeUp.AI.Structured;

namespace MemeUp.Evals;

/// <summary>Structured output of the eval-judge prompt (LLM-as-judge).</summary>
public sealed record JudgeVerdict(
    [property: Description("1-5: does the English explanation get the joke right, without invented facts?")] int HumourAccuracy,
    [property: Description("1-5: is the cultural note correct and useful (5 if none was needed and none was given)?")] int KulturnotizAccuracy,
    [property: Description("1-5: are the tasks correct, unambiguous and about the meme's language?")] int TaskQuality,
    [property: Description("1-5: is the Ukrainian explanation natural and faithful?")] int UkrainianQuality,
    [property: Description("Concrete problems found, each one sentence. Empty if none.")] IReadOnlyList<string> Issues) : ISelfValidating
{
    public double Mean => (HumourAccuracy + KulturnotizAccuracy + TaskQuality + UkrainianQuality) / 4.0;

    public IEnumerable<string> Validate()
    {
        foreach (var (name, value) in new[] { ("humourAccuracy", HumourAccuracy), ("kulturnotizAccuracy", KulturnotizAccuracy), ("taskQuality", TaskQuality), ("ukrainianQuality", UkrainianQuality) })
        {
            if (value is < 1 or > 5)
            {
                yield return $"{name} must be between 1 and 5.";
            }
        }
    }
}
