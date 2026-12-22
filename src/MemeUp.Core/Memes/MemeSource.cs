namespace MemeUp.Core.Memes;

/// <summary>Rules for a Meme Source: the link and the attribution learners see under every Meme (ADR-0003).</summary>
public static class MemeSource
{
    public const int MaxAttributionLength = 500;

    public static bool IsValidUrl(string? url) =>
        Uri.TryCreate(url?.Trim(), UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https";
}
