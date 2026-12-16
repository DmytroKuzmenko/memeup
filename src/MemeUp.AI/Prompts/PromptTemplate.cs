using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Extensions.AI;

namespace MemeUp.AI.Prompts;

/// <summary>
/// A versioned prompt file (prompts/*.md): front matter with <c>id</c>, <c>version</c>, <c>feature</c>, then
/// <c>## System</c> and <c>## User</c> sections with <c>{{placeholders}}</c>.
/// </summary>
public sealed partial class PromptTemplate
{
    private PromptTemplate(string id, int version, AiFeature feature, string description, string system, string user, string hash)
    {
        Id = id;
        Version = version;
        Feature = feature;
        Description = description;
        System = system;
        User = user;
        ContentHash = hash;
        Placeholders = [.. Placeholder().Matches(system + "\n" + user).Select(m => m.Groups[1].Value).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];
    }

    public string Id { get; }

    /// <summary>Bumped by hand on every change; the lock file enforces it.</summary>
    public int Version { get; }

    public AiFeature Feature { get; }

    public string Description { get; }

    public string System { get; }

    public string User { get; }

    /// <summary>First 12 hex chars of the SHA-256 of the file (line endings normalised).</summary>
    public string ContentHash { get; }

    public IReadOnlyList<string> Placeholders { get; }

    /// <summary>Recorded on every call, e.g. <c>meme-card@1#3f9a0c1d2e4b</c>.</summary>
    public string PromptVersion => $"{Id}@{Version}#{ContentHash}";

    /// <summary>
    /// Fills the placeholders. Missing and unknown variables are errors: a silently empty slot in a prompt
    /// produces confident nonsense, not an exception.
    /// </summary>
    public RenderedPrompt Render(IReadOnlyDictionary<string, string> variables)
    {
        ArgumentNullException.ThrowIfNull(variables);

        var missing = Placeholders.Where(p => !variables.ContainsKey(p)).ToList();
        var unknown = variables.Keys.Where(k => !Placeholders.Contains(k)).ToList();
        if (missing.Count > 0 || unknown.Count > 0)
        {
            throw new PromptRenderException(
                $"Prompt '{Id}': missing [{string.Join(", ", missing)}], unknown [{string.Join(", ", unknown)}].");
        }

        string Fill(string text) => Placeholder().Replace(text, m => variables[m.Groups[1].Value]);

        return new RenderedPrompt(this, [new ChatMessage(ChatRole.System, Fill(System)), new ChatMessage(ChatRole.User, Fill(User))]);
    }

    public static PromptTemplate Parse(string fileName, string content)
    {
        ArgumentNullException.ThrowIfNull(content);
        var text = content.ReplaceLineEndings("\n");
        var hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)))[..12];

        var match = Layout().Match(text);
        if (!match.Success)
        {
            throw new FormatException($"{fileName}: expected front matter, '## System' and '## User' sections.");
        }

        var meta = match.Groups["meta"].Value.Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(line => line.Split(':', 2))
            .Where(parts => parts.Length == 2)
            .ToDictionary(parts => parts[0].Trim(), parts => parts[1].Trim(), StringComparer.OrdinalIgnoreCase);

        string Meta(string key) => meta.TryGetValue(key, out var v) && v.Length > 0
            ? v
            : throw new FormatException($"{fileName}: front matter needs '{key}'.");

        return new PromptTemplate(
            Meta("id"),
            int.TryParse(Meta("version"), out var version) && version > 0 ? version : throw new FormatException($"{fileName}: 'version' must be a positive integer."),
            Enum.TryParse<AiFeature>(Meta("feature"), out var feature) ? feature : throw new FormatException($"{fileName}: unknown feature '{Meta("feature")}'."),
            meta.GetValueOrDefault("description", string.Empty),
            match.Groups["system"].Value.Trim(),
            match.Groups["user"].Value.Trim(),
            hash);
    }

    [GeneratedRegex(@"\{\{\s*([a-zA-Z][a-zA-Z0-9_]*)\s*\}\}")]
    private static partial Regex Placeholder();

    [GeneratedRegex(@"\A---\n(?<meta>.*?)\n---\n.*?^## System\s*\n(?<system>.*?)^## User\s*\n(?<user>.*)\z", RegexOptions.Singleline | RegexOptions.Multiline)]
    private static partial Regex Layout();
}

public sealed class PromptRenderException(string message) : InvalidOperationException(message)
{
    public PromptRenderException()
        : this("Prompt rendering failed.")
    {
    }

    public PromptRenderException(string message, Exception innerException)
        : this(message + " " + innerException?.Message)
    {
    }
}

/// <summary>Messages ready to send, still tied to the template they came from.</summary>
public sealed record RenderedPrompt(PromptTemplate Template, IReadOnlyList<ChatMessage> Messages);
