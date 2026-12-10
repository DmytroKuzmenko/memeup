namespace MemeUp.Api.Features.Curator;

internal static class CuratorValidation
{
    public const int NameMaxLength = 200;

    public static Dictionary<string, string[]> Name(string? name) =>
        string.IsNullOrWhiteSpace(name) ? new() { ["name"] = ["Required"] }
        : name.Trim().Length > NameMaxLength ? new() { ["name"] = ["TooLong"] }
        : [];

    /// <summary>Media must be our own (<c>/media/...</c>) or an absolute http(s) URL, e.g. a Meme Source link.</summary>
    public static bool IsAcceptableUrl(string? url) =>
        url is null
        || (url.StartsWith("/media/", StringComparison.Ordinal) && !url.Contains("..", StringComparison.Ordinal))
        || (Uri.TryCreate(url, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp));

    public static void Url(Dictionary<string, string[]> errors, string field, string? url)
    {
        if (!IsAcceptableUrl(url))
        {
            errors[field] = ["InvalidUrl"];
        }
    }
}
