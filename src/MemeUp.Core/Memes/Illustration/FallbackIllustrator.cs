using MemeUp.AI;
using MemeUp.AI.Prompts;
using MemeUp.AI.Routing;
using MemeUp.AI.Structured;
using MemeUp.Core.Memes.Pipeline;
using MemeUp.Core.Storage;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace MemeUp.Core.Memes.Illustration;

/// <summary>A stored Fallback Illustration and how it was made.</summary>
/// <param name="Generated">True when an image model drew the scene; false for the plain typographic version.</param>
public sealed record FallbackIllustrationResult(string ImageUrl, string Caption, bool Generated, string Summary);

/// <summary>
/// Makes a Fallback Illustration (ADR-0003) for a Meme whose original cannot be used: a text model writes a neutral
/// brief (checked for names and style references), an image model draws it with a fixed plain style, and the German
/// caption is drawn on top. Without an image model, or when its budget is spent, the caption goes on a plain
/// background instead, so a Curator always gets something usable.
/// </summary>
#pragma warning disable MEAI001 // IImageGenerator is experimental in Microsoft.Extensions.AI 10.x
public sealed partial class FallbackIllustrator(
    IPromptLibrary prompts,
    [FromKeyedServices(AiFeature.CardGeneration)] IChatClient briefWriter,
    [FromKeyedServices(AiFeature.Illustration)] IImageGenerator images,
    IMediaStorage media,
    ILogger<FallbackIllustrator> logger)
{
    public const int MaxCaptionLength = 120;

    public async Task<FallbackIllustrationResult> CreateAsync(Meme meme, string? caption, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(meme);

        IllustrationBrief? brief = null;
        string? skipped = null;
        try
        {
            brief = (await briefWriter.GetObjectAsync<IllustrationBrief>(
                PipelinePrompts.IllustrationBrief(prompts, meme.Transcript, meme.Scene, meme.Attribution),
                extraChecks: b => b.NamesFrom(meme.Attribution),
                cancellationToken: ct)).Value;
        }
        catch (Exception ex) when (ex is AiFeatureUnavailableException or StructuredOutputException)
        {
            skipped = $"no brief ({Reason(ex)})";
        }

        var text = Shorten(caption) ?? Shorten(brief?.Caption) ?? Shorten(meme.Transcript)
            ?? throw new InvalidOperationException("A Fallback Illustration needs a caption: the Meme has no transcript.");

        byte[]? scene = null;
        if (brief is not null)
        {
            try
            {
                scene = await DrawAsync(brief, ct);
                skipped = scene is null ? "the image model returned no image" : null;
            }
            catch (AiFeatureUnavailableException ex)
            {
                skipped = $"no image ({Reason(ex)})";
            }
        }

        if (skipped is not null)
        {
            LogTypographic(logger, meme.Id, skipped);
        }

        using var stream = new MemoryStream(CaptionComposer.Compose(scene, text), writable: false);
        var saved = await media.SaveImageAsync(stream, ct);
        var url = saved.Media?.Url ?? throw new InvalidOperationException($"The Fallback Illustration was not stored: {saved.Rejection}.");

        return new FallbackIllustrationResult(url, text, scene is not null, scene is not null ? $"generated: {brief!.Scene}" : $"typographic: {skipped}");
    }

    private async Task<byte[]?> DrawAsync(IllustrationBrief brief, CancellationToken ct)
    {
        var (template, prompt) = PipelinePrompts.FallbackIllustration(prompts, brief);
        var response = await PromptScope.RunAsync(template, () => images.GenerateAsync(
            new ImageGenerationRequest(prompt),
            new ImageGenerationOptions { Count = 1, ImageSize = new System.Drawing.Size(1024, 1024), ResponseFormat = ImageGenerationResponseFormat.Data },
            ct));

        return response.Contents.OfType<DataContent>().FirstOrDefault()?.Data.ToArray();
    }

    private static string Reason(Exception ex) => ex is AiFeatureUnavailableException unavailable
        ? unavailable.Reason.ToString()
        : "the brief failed validation";

    private static string? Shorten(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        var oneLine = string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return oneLine.Length <= MaxCaptionLength ? oneLine : oneLine[..(MaxCaptionLength - 1)].TrimEnd() + "…";
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Fallback Illustration for Meme {MemeId} is typographic: {Reason}")]
    private static partial void LogTypographic(ILogger logger, Guid memeId, string reason);
}
#pragma warning restore MEAI001
