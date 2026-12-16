using MemeUp.AI;
using MemeUp.AI.Prompts;
using MemeUp.AI.Routing;
using MemeUp.AI.Structured;
using MemeUp.Core.Persistence;
using MemeUp.Core.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;

namespace MemeUp.Core.Memes.Pipeline;

/// <summary>
/// Pipeline v1 (PRD 6.1): fetch → analyse (vision + OCR) → Meme Card → draft Tasks → Review Queue.
/// Each step is persisted as it finishes, so a Curator (and later the Sandbox) can watch progress.
/// Moderation, critic, Tasks and media enhancement join as further steps.
/// </summary>
public sealed class MemePipeline(
    MemeUpDbContext db,
    SafeImageFetcher fetcher,
    IMediaStorage media,
    IPromptLibrary prompts,
    [FromKeyedServices(AiFeature.MemeAnalysis)] IChatClient analysis,
    [FromKeyedServices(AiFeature.CardGeneration)] IChatClient cards,
    [FromKeyedServices(AiFeature.TaskGeneration)] IChatClient taskWriter,
    TimeProvider clock)
{
    public const string ExplanationLanguages = "English (field en), Ukrainian (field uk) and simple German at CEFR B1 (field de)";

    public async Task RunAsync(PipelineRun run, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(run);
        var meme = await db.Memes.SingleAsync(m => m.Id == run.MemeId, ct);

        try
        {
            await StepAsync(run, "fetch", async () =>
            {
                if (meme.ImageUrl is not null)
                {
                    return "uploaded image";
                }

                var stored = await fetcher.FetchAsync(new Uri(meme.SourceUrl!), ct);
                meme.ImageUrl = stored.Url;
                return $"{stored.ContentType}, {stored.Length / 1024} KB";
            }, ct);

            var result = await StepAsync(run, "analyze", async () =>
            {
                var image = await media.ReadAsync(meme.ImageUrl!, ct) ?? throw new PipelineStepException("The stored image is missing.");
                var prompt = prompts.Find("meme-analysis").Render(new Dictionary<string, string> { ["note"] = meme.Attribution ?? string.Empty });
                prompt.Messages[^1].Contents.Add(new DataContent(image.Bytes, image.ContentType));

                var analysed = (await analysis.GetObjectAsync<MemeAnalysis>(prompt, cancellationToken: ct)).Value;
                if (!analysed.IsMeme)
                {
                    throw new PipelineStepException("This does not look like a meme or a humorous image.");
                }

                if (!analysed.IsGerman)
                {
                    throw new PipelineStepException("No German text or German context found; MemeUp teaches German.");
                }

                meme.Transcript = analysed.Transcript;
                meme.Scene = analysed.Scene;
                meme.Attribution ??= analysed.RecognisedSource;
                return $"{analysed.Transcript.Length} chars of text";
            }, ct);

            await StepAsync(run, "card", async () =>
            {
                var prompt = prompts.Find("meme-card").Render(new Dictionary<string, string>
                {
                    ["transcript"] = meme.Transcript ?? string.Empty,
                    ["scene"] = meme.Scene ?? string.Empty,
                    ["source"] = meme.Attribution ?? "unknown",
                    ["explanation_languages"] = ExplanationLanguages,
                });

                var card = await cards.GetObjectAsync<MemeCard>(prompt, cancellationToken: ct);
                meme.Card = card.Value;
                return $"CEFR {card.Value.CefrLevel}, {card.Value.Vocabulary.Count} vocabulary items" +
                    (card.RepairRounds > 0 ? $", {card.RepairRounds} repair round(s)" : string.Empty);
            }, ct);

            await StepAsync(run, "tasks", async () =>
            {
                var card = meme.Card!;
                var prompt = prompts.Find("task-generation").Render(new Dictionary<string, string>
                {
                    ["cefr_level"] = card.CefrLevel,
                    ["meme_card"] = System.Text.Json.JsonSerializer.Serialize(new
                    {
                        card.Transcript,
                        Meaning = card.En.Translation,
                        Joke = card.En.Humour,
                        card.En.Kulturnotiz,
                        card.Vocabulary,
                        card.GrammarFocus,
                    }, StructuredOutput.JsonOptions),
                });

                var generated = await taskWriter.GetObjectAsync<GeneratedTaskSet>(prompt, cancellationToken: ct);
                meme.DraftTasks = generated.Value.Tasks;
                return string.Join(", ", generated.Value.Tasks.GroupBy(t => t.Type).Select(g => $"{g.Count()} {g.Key}")) +
                    (generated.RepairRounds > 0 ? $", {generated.RepairRounds} repair round(s)" : string.Empty);
            }, ct);

            meme.Status = MemeStatus.ReadyForReview;
            Finish(run, PipelineRunStatus.Succeeded, error: null);
        }
        catch (Exception ex) when (ex is PipelineStepException or AiFeatureUnavailableException or StructuredOutputException or ImageFetchException)
        {
            meme.Status = MemeStatus.Failed;
            Finish(run, PipelineRunStatus.Failed, ex.Message);
        }

        await db.SaveChangesAsync(ct);
    }

    private async Task<string?> StepAsync(PipelineRun run, string name, Func<Task<string?>> body, CancellationToken ct)
    {
        var step = new PipelineStep { Name = name, Status = PipelineStepStatus.Running, StartedAt = clock.GetUtcNow() };
        run.Steps.Add(step);
        await db.SaveChangesAsync(ct);

        try
        {
            step.Detail = await body();
            step.Status = PipelineStepStatus.Succeeded;
            return step.Detail;
        }
        catch (Exception ex)
        {
            step.Status = PipelineStepStatus.Failed;
            step.Error = ex.Message;
            throw;
        }
        finally
        {
            step.FinishedAt = clock.GetUtcNow();
            await db.SaveChangesAsync(ct);
        }
    }

    private void Finish(PipelineRun run, PipelineRunStatus status, string? error)
    {
        run.Status = status;
        run.Error = error;
        run.FinishedAt = clock.GetUtcNow();
    }
}

/// <summary>A step decided the Meme cannot go on (not a meme, no German, image missing).</summary>
public sealed class PipelineStepException(string message) : Exception(message)
{
    public PipelineStepException()
        : this("Pipeline step failed.")
    {
    }

    public PipelineStepException(string message, Exception innerException)
        : this($"{message} {innerException?.Message}")
    {
    }
}

public static class PipelineRegistration
{
    public static IServiceCollection AddMemePipeline(this IServiceCollection services, Microsoft.Extensions.Configuration.IConfiguration configuration)
    {
        services.AddOptions<ImageFetchOptions>().Bind(configuration.GetSection(ImageFetchOptions.SectionName));
        services.AddOptions<MediaOptions>().Bind(configuration.GetSection(MediaOptions.SectionName));
        services.AddSingleton<LocalMediaStorage>();
        services.AddSingleton<IMediaStorage>(sp => sp.GetRequiredService<LocalMediaStorage>());
        SafeImageFetcher.Register(services);
        services.AddScoped<PipelineDispatcher>();
        services.AddScoped<MemePipeline>();
        return services;
    }
}
