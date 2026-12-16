using System.Reflection;

namespace MemeUp.AI.Prompts;

/// <summary>All prompts embedded in this assembly from the repository's prompts/ folder (ADR-0007).</summary>
public interface IPromptLibrary
{
    IReadOnlyCollection<PromptTemplate> All { get; }

    PromptTemplate Find(string id);
}

public sealed class EmbeddedPromptLibrary : IPromptLibrary
{
    private const string ResourcePrefix = "prompts/";
    private readonly Dictionary<string, PromptTemplate> _prompts;

    public EmbeddedPromptLibrary()
        : this(typeof(EmbeddedPromptLibrary).Assembly)
    {
    }

    internal EmbeddedPromptLibrary(Assembly assembly)
    {
        _prompts = assembly.GetManifestResourceNames()
            .Where(n => n.StartsWith(ResourcePrefix, StringComparison.Ordinal) && n.EndsWith(".md", StringComparison.Ordinal)
                && !n.EndsWith("README.md", StringComparison.Ordinal))
            .Select(n =>
            {
                using var stream = assembly.GetManifestResourceStream(n)!;
                using var reader = new StreamReader(stream);
                return PromptTemplate.Parse(n, reader.ReadToEnd());
            })
            .ToDictionary(p => p.Id, StringComparer.Ordinal);
    }

    public IReadOnlyCollection<PromptTemplate> All => _prompts.Values;

    public PromptTemplate Find(string id) =>
        _prompts.TryGetValue(id, out var prompt) ? prompt : throw new KeyNotFoundException($"No prompt with id '{id}' in prompts/.");
}
