using System.ComponentModel;

namespace MemeUp.Core.Content;

/// <summary>
/// The language a Learner reads explanations in (CONTEXT.md): the UI language, or simple German (B1) when they turn
/// on "Erklär's auf Deutsch".
/// </summary>
public enum ExplanationLanguage
{
    En = 0,
    Uk = 1,
    De = 2,
}

/// <summary>One short text in every Explanation Language.</summary>
public sealed record LocalizedText(
    [property: Description("In English.")] string En,
    [property: Description("In Ukrainian (not Russian).")] string Uk,
    [property: Description("In simple German, CEFR B1.")] string De)
{
    public string For(ExplanationLanguage language) => language switch
    {
        ExplanationLanguage.Uk => Uk,
        ExplanationLanguage.De => De,
        _ => En,
    };

    public IEnumerable<string> Validate(string field)
    {
        if (string.IsNullOrWhiteSpace(En) || string.IsNullOrWhiteSpace(Uk) || string.IsNullOrWhiteSpace(De))
        {
            yield return $"{field}: en, uk and de are all required.";
            yield break;
        }

        foreach (var problem in LanguageChecks.Problems(Uk, ExplanationLanguage.Uk))
        {
            yield return $"{field}.uk: {problem}";
        }

        foreach (var problem in LanguageChecks.Problems(De, ExplanationLanguage.De))
        {
            yield return $"{field}.de: {problem}";
        }
    }

    public IReadOnlyDictionary<string, string> ToDictionary() =>
        new Dictionary<string, string> { ["en"] = En, ["uk"] = Uk, ["de"] = De };
}

/// <summary>
/// Cheap script checks on generated text. Models mix up Ukrainian and Russian surprisingly often; a learner would
/// notice at once. Letters that exist in Russian but not in Ukrainian give it away.
/// </summary>
public static class LanguageChecks
{
    private static readonly System.Buffers.SearchValues<char> RussianOnly = System.Buffers.SearchValues.Create("ыэъёЫЭЪЁ");

    public static IEnumerable<string> Problems(string? text, ExplanationLanguage language)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            yield break;
        }

        var cyrillic = text.Any(IsCyrillic);
        switch (language)
        {
            case ExplanationLanguage.Uk when !cyrillic:
                yield return "must be written in Ukrainian (Cyrillic script).";
                break;
            case ExplanationLanguage.Uk when text.AsSpan().ContainsAny(RussianOnly):
                yield return "looks like Russian (ы, э, ъ or ё); write Ukrainian.";
                break;
            case ExplanationLanguage.De or ExplanationLanguage.En when cyrillic:
                yield return "must not contain Cyrillic text.";
                break;
        }
    }

    public static bool IsUkrainian(string? text) => !string.IsNullOrWhiteSpace(text) && !Problems(text, ExplanationLanguage.Uk).Any();

    private static bool IsCyrillic(char c) => c is >= '\u0400' and <= '\u04FF';
}
