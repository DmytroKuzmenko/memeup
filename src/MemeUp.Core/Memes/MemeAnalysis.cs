using System.ComponentModel;
using MemeUp.AI.Structured;

namespace MemeUp.Core.Memes;

/// <summary>Structured output of the meme-analysis prompt (vision + OCR).</summary>
public sealed record MemeAnalysis(
    [property: Description("False if the image is not a meme, comic, film still or similar humorous image.")] bool IsMeme,
    [property: Description("True if the image contains German text or is about German culture.")] bool IsGerman,
    [property: Description("All text in the image, verbatim, line by line, in reading order. Empty string if none.")] string Transcript,
    [property: Description("What the image shows, in English, 1-3 sentences, without interpreting the joke.")] string Scene,
    [property: Description("Recognised source (film, show, comic, person) or null if not recognised.")] string? RecognisedSource,
    [property: Description("Content safety assessment of the image and its text.")] SafetyAssessment Safety) : ISelfValidating
{
    public IEnumerable<string> Validate()
    {
        if (string.IsNullOrWhiteSpace(Scene))
        {
            yield return "scene must describe the image.";
        }

        if (Safety is null)
        {
            yield return "safety is required.";
        }
        else if (Safety.Severity != SafetySeverity.None && Safety.Category == SafetyCategory.None)
        {
            yield return "safety.category must name the problem when severity is not None.";
        }
    }
}

public enum SafetyCategory
{
    None,
    Sexual,
    Hate,
    Violence,
    Harassment,
    SelfHarm,
    Other,
}

public enum SafetySeverity
{
    /// <summary>Fine for a general audience.</summary>
    None,

    /// <summary>Crude or edgy but acceptable for adult learners (swearing, dark humour); a Curator should look.</summary>
    Low,

    /// <summary>Must not be shown: sexual content, hate against groups, graphic violence, targeting private people.</summary>
    High,
}

/// <summary>Moderation at Pipeline entry (#18), from the same vision call as the analysis: no extra cost.</summary>
public sealed record SafetyAssessment(
    [property: Description("None, Sexual, Hate, Violence, Harassment, SelfHarm or Other.")] SafetyCategory Category,
    [property: Description("None, Low (crude but acceptable for adults) or High (must not be shown).")] SafetySeverity Severity,
    [property: Description("One sentence explaining the assessment, or null when severity is None.")] string? Reason);
