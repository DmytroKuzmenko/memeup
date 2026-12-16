using System.Text;

namespace MemeUp.AI.Telemetry;

/// <summary>
/// <c>Langfuse</c> section. With both keys set, AI spans are also exported to Langfuse over OTLP/HTTP
/// (ADR-0008). Keys come from environment variables (<c>Langfuse__PublicKey</c>, <c>Langfuse__SecretKey</c>).
/// </summary>
public sealed class LangfuseOptions
{
    public const string SectionName = "Langfuse";

    public Uri BaseUrl { get; set; } = new("https://cloud.langfuse.com");

    public string? PublicKey { get; set; }

    public string? SecretKey { get; set; }

    public bool Enabled => !string.IsNullOrWhiteSpace(PublicKey) && !string.IsNullOrWhiteSpace(SecretKey);

    /// <summary>Langfuse's OTLP traces endpoint.</summary>
    public Uri TracesEndpoint => new(BaseUrl, "/api/public/otel/v1/traces");

    /// <summary>OTLP header string: Basic auth with the project's key pair.</summary>
    public string Headers =>
        "Authorization=Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes($"{PublicKey}:{SecretKey}"));
}
