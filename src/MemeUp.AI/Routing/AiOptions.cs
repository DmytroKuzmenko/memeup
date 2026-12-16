using System.ComponentModel.DataAnnotations;

namespace MemeUp.AI.Routing;

/// <summary>
/// <c>AI</c> configuration section:
/// <code>
/// "AI": {
///   "Providers": { "deepseek": { "Endpoint": "https://api.deepseek.com/v1", "ApiKey": "…" } },
///   "Features":  { "TaskGeneration": { "Provider": "deepseek", "Model": "deepseek-chat",
///                                      "Fallback": { "Provider": "openrouter", "Model": "…" } } }
/// }
/// </code>
/// Any OpenAI-compatible endpoint works (DeepSeek, OpenRouter, a local server). API keys come from
/// environment variables or user secrets, never from committed files.
/// </summary>
public sealed class AiOptions
{
    public const string SectionName = "AI";

    public Dictionary<string, AiProviderOptions> Providers { get; init; } = new(StringComparer.OrdinalIgnoreCase);

    public Dictionary<AiFeature, AiRoute> Features { get; init; } = [];
}

public sealed class AiProviderOptions
{
    [Required]
    public Uri? Endpoint { get; set; }

    public string? ApiKey { get; set; }
}

/// <summary>A provider and model.</summary>
public class AiTarget
{
    [Required]
    public string Provider { get; set; } = string.Empty;

    [Required]
    public string Model { get; set; } = string.Empty;
}

/// <summary>A feature's primary target and an optional fallback used when the primary keeps failing.</summary>
public sealed class AiRoute : AiTarget
{
    public AiTarget? Fallback { get; set; }

    /// <summary>
    /// Whether the provider supports OpenAI-style <c>json_schema</c> response formats. When false (e.g. DeepSeek),
    /// structured output asks for plain JSON and puts the schema into the prompt instead.
    /// </summary>
    public bool NativeJsonSchema { get; set; } = true;
}
