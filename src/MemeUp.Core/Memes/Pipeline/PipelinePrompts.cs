using System.Text.Json;
using MemeUp.AI.Prompts;
using MemeUp.AI.Structured;

namespace MemeUp.Core.Memes.Pipeline;

/// <summary>
/// How Pipeline stages fill their prompts. Shared by the Pipeline and the eval harness, so Eval Runs score exactly
/// what production sends.
/// </summary>
public static class PipelinePrompts
{
    public const string ExplanationLanguages = "English (field en), Ukrainian (field uk) and simple German at CEFR B1 (field de)";

    public static RenderedPrompt Analysis(IPromptLibrary prompts, string? note) =>
        Find(prompts, "meme-analysis").Render(new Dictionary<string, string> { ["note"] = note ?? string.Empty });

    public static RenderedPrompt Card(IPromptLibrary prompts, string? transcript, string? scene, string? source) =>
        Find(prompts, "meme-card").Render(new Dictionary<string, string>
        {
            ["transcript"] = transcript ?? string.Empty,
            ["scene"] = scene ?? string.Empty,
            ["source"] = source ?? "unknown",
            ["explanation_languages"] = ExplanationLanguages,
        });

    public static RenderedPrompt Tasks(IPromptLibrary prompts, MemeCard card)
    {
        ArgumentNullException.ThrowIfNull(card);
        return Find(prompts, "task-generation").Render(new Dictionary<string, string>
        {
            ["cefr_level"] = card.CefrLevel,
            ["meme_card"] = JsonSerializer.Serialize(new
            {
                card.Transcript,
                Meaning = card.En.Translation,
                Joke = card.En.Humour,
                card.En.Kulturnotiz,
                card.Vocabulary,
                card.GrammarFocus,
            }, StructuredOutput.JsonOptions),
        });
    }

    private static PromptTemplate Find(IPromptLibrary prompts, string id)
    {
        ArgumentNullException.ThrowIfNull(prompts);
        return prompts.Find(id);
    }
}
