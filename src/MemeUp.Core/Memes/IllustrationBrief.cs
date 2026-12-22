using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;
using MemeUp.AI.Structured;

namespace MemeUp.Core.Memes;

/// <summary>What a Fallback Illustration shows: a neutral scene for the image model and the German caption to overlay.</summary>
public sealed partial record IllustrationBrief(
    [property: Description("The situation as a neutral picture, in English, generic people and objects only."), Required, MaxLength(300)]
    string Scene,
    [property: Description("The meme's key German line, cut from the transcript, at most 120 characters."), Required, MaxLength(120)]
    string Caption) : ISelfValidating
{
    public IEnumerable<string> Validate()
    {
        if (StyleReference().IsMatch(Scene ?? string.Empty))
        {
            yield return "scene: must not refer to a style, artist or existing work.";
        }
    }

    /// <summary>
    /// The scene must not name the Meme Source (film, series, person): an image model would draw what it knows of it.
    /// Deterministic, after the model: prompts alone do not guarantee this.
    /// </summary>
    public IEnumerable<string> NamesFrom(string? attribution)
    {
        foreach (var word in Words().Matches(attribution ?? string.Empty).Select(m => m.Value).Where(w => w.Length >= 4).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (Scene.Contains(word, StringComparison.OrdinalIgnoreCase))
            {
                yield return $"scene: must not name '{word}' from the source.";
            }
        }
    }

    [GeneratedRegex(@"\b(in the style of|style of|à la|inspired by|parody of|pixar|disney|anime|manga|simpsons|ghibli)\b", RegexOptions.IgnoreCase)]
    private static partial Regex StyleReference();

    [GeneratedRegex(@"\p{L}[\p{L}\p{N}'’-]*")]
    private static partial Regex Words();
}
