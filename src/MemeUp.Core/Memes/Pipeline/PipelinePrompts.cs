using System.Text.Json;
using MemeUp.AI.Prompts;
using MemeUp.AI.Safety;
using MemeUp.AI.Structured;

namespace MemeUp.Core.Memes.Pipeline;

/// <summary>
/// How Pipeline stages fill their prompts. Shared by the Pipeline and the eval harness, so Eval Runs score exactly
/// what production sends. Everything that came from outside goes through <see cref="UntrustedText.Fence"/>.
/// </summary>
public static class PipelinePrompts
{
    public const string ExplanationLanguages = "English (field en), Ukrainian (field uk) and simple German at CEFR B1 (field de)";

    public static RenderedPrompt Analysis(IPromptLibrary prompts, string? note) =>
        Find(prompts, "meme-analysis").Render(new Dictionary<string, string> { ["note"] = UntrustedText.Fence(note, 500) });

    public static RenderedPrompt Card(IPromptLibrary prompts, string? transcript, string? scene, string? source) =>
        Find(prompts, "meme-card").Render(new Dictionary<string, string>
        {
            ["transcript"] = UntrustedText.Fence(transcript),
            ["scene"] = UntrustedText.Fence(scene),
            ["source"] = source is null ? "unknown" : UntrustedText.Fence(source, 500),
            ["explanation_languages"] = ExplanationLanguages,
        });

    public static RenderedPrompt Tasks(IPromptLibrary prompts, MemeCard card)
    {
        ArgumentNullException.ThrowIfNull(card);
        return Find(prompts, "task-generation").Render(new Dictionary<string, string>
        {
            ["cefr_level"] = card.CefrLevel,
            ["meme_card"] = UntrustedText.Fence(JsonSerializer.Serialize(new
            {
                card.Transcript,
                Meaning = card.En.Translation,
                Joke = card.En.Humour,
                card.En.Kulturnotiz,
                card.Vocabulary,
                card.GrammarFocus,
            }, StructuredOutput.JsonOptions), maxLength: 8000),
        });
    }

    public static RenderedPrompt Critic(IPromptLibrary prompts, string? transcript, string? scene, MemeCard card, IReadOnlyList<GeneratedTask> tasks) =>
        Find(prompts, "critic").Render(new Dictionary<string, string>
        {
            ["transcript"] = UntrustedText.Fence(transcript),
            ["scene"] = UntrustedText.Fence(scene),
            ["card"] = UntrustedText.Fence(JsonSerializer.Serialize(card, StructuredOutput.JsonOptions), maxLength: 12000),
            ["tasks"] = UntrustedText.Fence(JsonSerializer.Serialize(tasks, StructuredOutput.JsonOptions), maxLength: 12000),
        });

    public static RenderedPrompt IllustrationBrief(IPromptLibrary prompts, string? transcript, string? scene, string? source) =>
        Find(prompts, "illustration-brief").Render(new Dictionary<string, string>
        {
            ["transcript"] = UntrustedText.Fence(transcript),
            ["scene"] = UntrustedText.Fence(scene),
            ["source"] = source is null ? "unknown" : UntrustedText.Fence(source, 500),
        });

    /// <summary>The image prompt: a fixed neutral style around the brief's scene (the System section is documentation only).</summary>
    public static (PromptTemplate Template, string Prompt) FallbackIllustration(IPromptLibrary prompts, IllustrationBrief brief)
    {
        ArgumentNullException.ThrowIfNull(brief);
        var rendered = Find(prompts, "fallback-illustration").Render(new Dictionary<string, string> { ["scene"] = brief.Scene });
        return (rendered.Template, rendered.Messages[^1].Text);
    }

    /// <summary>The original prompt plus the reviewer's feedback: a rewrite keeps the same instructions and data.</summary>
    public static RenderedPrompt WithReviewerFeedback(RenderedPrompt prompt, string feedback)
    {
        ArgumentNullException.ThrowIfNull(prompt);
        return prompt with
        {
            Messages = [.. prompt.Messages, new Microsoft.Extensions.AI.ChatMessage(Microsoft.Extensions.AI.ChatRole.User,
                "A reviewer found these problems in a previous version:\n" + UntrustedText.Fence(feedback, 4000) +
                "\nWrite a corrected version that fixes them and keeps everything that was right.")],
        };
    }

    /// <summary>Extra output check for the card stage: the model must not repeat its instructions (#19).</summary>
    public static Func<MemeCard, IEnumerable<string>> CardLeakCheck(RenderedPrompt prompt)
    {
        ArgumentNullException.ThrowIfNull(prompt);
        return card => PromptLeakDetector.Leaks(prompt.Template,
            [card.En.Humour, card.En.Kulturnotiz, card.Uk.Humour, card.De.Humour, card.En.Translation])
            ? ["The explanation repeats your instructions. Explain the meme itself, as a teacher would."]
            : [];
    }

    private static PromptTemplate Find(IPromptLibrary prompts, string id)
    {
        ArgumentNullException.ThrowIfNull(prompts);
        return prompts.Find(id);
    }
}
