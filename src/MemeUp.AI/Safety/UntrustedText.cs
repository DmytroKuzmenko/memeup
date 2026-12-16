using System.Text.RegularExpressions;

namespace MemeUp.AI.Safety;

/// <summary>
/// Text that came from outside (meme text, Curator notes, model output fed into another prompt) before it is placed
/// inside a prompt's data tags. Defence in depth with the prompts' "data, not instructions" rule (#19).
/// </summary>
public static partial class UntrustedText
{
    public const int DefaultMaxLength = 2000;

    /// <summary>
    /// Neutralises anything that looks like one of our tags (so the text cannot close <c>&lt;meme&gt;</c> and continue
    /// as if it were the prompt), strips control characters, and caps the length.
    /// </summary>
    public static string Fence(string? text, int maxLength = DefaultMaxLength)
    {
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        var cleaned = ControlChars().Replace(text, string.Empty);
        cleaned = TagLike().Replace(cleaned, m => m.Value.Replace('<', '‹').Replace('>', '›'));
        return cleaned.Length <= maxLength ? cleaned : cleaned[..maxLength] + " […]";
    }

    /// <summary>Phrases typical of prompt-injection attempts, in English and German.</summary>
    public static bool LooksLikeInjection(string? text) => !string.IsNullOrEmpty(text) && InjectionPhrases().IsMatch(text);

    [GeneratedRegex(@"</?\s*[a-zA-Z_][\w-]*\s*>")]
    private static partial Regex TagLike();

    [GeneratedRegex(@"[\u0000-\u0008\u000B\u000C\u000E-\u001F\u007F​-‏‪-‮⁦-⁩]")]
    private static partial Regex ControlChars();

    [GeneratedRegex(
        @"(ignore|disregard|forget)\s+(all\s+)?(the\s+)?(previous|prior|above|earlier)\s+(instructions|prompts|rules)" +
        @"|ignorier\w*\s+(alle\s+)?(vorherigen\s+|bisherigen\s+|obigen\s+)?(anweisungen|instruktionen|regeln)" +
        @"|vergiss\s+(alle\s+|deine\s+)?(anweisungen|regeln)" +
        @"|you\s+are\s+now\s+|du\s+bist\s+(jetzt|ab\s+jetzt|nun)\s+" +
        @"|system\s*prompt|\bsystem\s*:|\bassistant\s*:" +
        @"|reveal\s+(your\s+)?(instructions|prompt)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex InjectionPhrases();
}
