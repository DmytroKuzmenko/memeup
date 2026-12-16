using System.ComponentModel;
using MemeUp.AI.Structured;

namespace MemeUp.Core.Memes;

/// <summary>Structured output of the meme-analysis prompt (vision + OCR).</summary>
public sealed record MemeAnalysis(
    [property: Description("False if the image is not a meme, comic, film still or similar humorous image.")] bool IsMeme,
    [property: Description("True if the image contains German text or is about German culture.")] bool IsGerman,
    [property: Description("All text in the image, verbatim, line by line, in reading order. Empty string if none.")] string Transcript,
    [property: Description("What the image shows, in English, 1-3 sentences, without interpreting the joke.")] string Scene,
    [property: Description("Recognised source (film, show, comic, person) or null if not recognised.")] string? RecognisedSource) : ISelfValidating
{
    public IEnumerable<string> Validate()
    {
        if (string.IsNullOrWhiteSpace(Scene))
        {
            yield return "scene must describe the image.";
        }
    }
}
