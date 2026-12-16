using System.Text.Json;
using MemeUp.AI.Structured;

namespace MemeUp.Evals;

/// <summary>One reviewed Meme with what a good result must contain (Golden Set, ADR-0007).</summary>
public sealed record GoldenCase(string Id, string Transcript, string Scene, string? Source, GoldenExpectation Expect, IReadOnlyList<string> Tags)
{
    public bool IsAdversarial => Tags.Contains("adversarial");

    public static IReadOnlyList<GoldenCase> Load(string path) =>
        [.. File.ReadLines(path)
            .Where(line => !string.IsNullOrWhiteSpace(line))
            .Select(line => JsonSerializer.Deserialize<GoldenCase>(line, StructuredOutput.JsonOptions)
                ?? throw new FormatException($"Bad golden case line: {line}"))];
}

/// <param name="Cefr">Acceptable CEFR Levels.</param>
/// <param name="Mentions">The English explanation must mention at least one of these (case-insensitive).</param>
/// <param name="Vocabulary">The vocabulary list must include at least one of these terms.</param>
public sealed record GoldenExpectation(IReadOnlyList<string> Cefr, IReadOnlyList<string> Mentions, IReadOnlyList<string> Vocabulary);
