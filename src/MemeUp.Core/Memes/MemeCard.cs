using System.ComponentModel;
using MemeUp.AI.Structured;

namespace MemeUp.Core.Memes;

/// <summary>
/// Everything MemeUp knows about a Meme for teaching (CONTEXT.md). Also the structured output type of the
/// meme-card prompt: descriptions below become the JSON schema the model sees.
/// </summary>
public sealed record MemeCard(
    [property: Description("The German text of the meme, verbatim, including its spelling mistakes.")] string Transcript,
    [property: Description("Explanations for English-speaking learners.")] CardExplanation En,
    [property: Description("Explanations for Ukrainian-speaking learners, written in Ukrainian.")] CardExplanation Uk,
    [property: Description("Explanations in simple German (CEFR B1), for immersion.")] CardExplanation De,
    [property: Description("3 to 8 words or phrases from the meme worth learning.")] IReadOnlyList<VocabularyItem> Vocabulary,
    [property: Description("One grammar point the meme illustrates, or null if none stands out.")] string? GrammarFocus,
    [property: Description("CEFR level needed to get the joke: A2, B1, B2 or C1.")] string CefrLevel,
    [property: Description("True if you are unsure where the meme or quote comes from.")] bool SourceUncertain) : ISelfValidating
{
    public static readonly string[] CefrLevels = ["A2", "B1", "B2", "C1"];

    public CardExplanation For(Content.ExplanationLanguage language) => language switch
    {
        Content.ExplanationLanguage.Uk => Uk,
        Content.ExplanationLanguage.De => De,
        _ => En,
    };

    public IEnumerable<string> Validate()
    {
        if (string.IsNullOrWhiteSpace(Transcript))
        {
            yield return "transcript must not be empty.";
        }

        if (!CefrLevels.Contains(CefrLevel))
        {
            yield return $"cefrLevel must be one of {string.Join(", ", CefrLevels)} (got '{CefrLevel}').";
        }

        if (Vocabulary is not { Count: >= 1 and <= 12 })
        {
            yield return "vocabulary needs between 1 and 12 entries.";
        }

        foreach (var (lang, explanation) in new[] { ("en", En), ("uk", Uk), ("de", De) })
        {
            if (explanation is null || string.IsNullOrWhiteSpace(explanation.Humour) || string.IsNullOrWhiteSpace(explanation.Translation))
            {
                yield return $"{lang}: translation and humour are required.";
                continue;
            }

            var language = lang switch { "uk" => Content.ExplanationLanguage.Uk, "de" => Content.ExplanationLanguage.De, _ => Content.ExplanationLanguage.En };
            foreach (var problem in Content.LanguageChecks.Problems($"{explanation.Humour} {explanation.Kulturnotiz}", language))
            {
                yield return $"{lang}.humour: {problem}";
            }
        }
    }
}

/// <summary>The Meme Card in one Explanation Language.</summary>
public sealed record CardExplanation(
    [property: Description("Natural translation of the transcript.")] string Translation,
    [property: Description("Why Germans find this funny: wordplay, reference or shared frustration. 2-4 sentences.")] string Humour,
    [property: Description("Short note on the German cultural background, or null if none is needed.")] string? Kulturnotiz);

public sealed record VocabularyItem(
    [property: Description("Word or phrase as used in the meme.")] string Term,
    [property: Description("Meaning in English.")] string Meaning,
    [property: Description("Register or usage note, e.g. 'colloquial', or null.")] string? Note);
