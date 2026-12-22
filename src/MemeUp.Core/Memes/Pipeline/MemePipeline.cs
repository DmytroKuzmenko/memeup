using MemeUp.AI;
using MemeUp.AI.Prompts;
using System.Diagnostics;
using MemeUp.AI.Routing;
using MemeUp.AI.Safety;
using MemeUp.AI.Structured;
using MemeUp.Core.Persistence;
using MemeUp.Core.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;

namespace MemeUp.Core.Memes.Pipeline;

/// <summary>
/// Pipeline v1 (PRD 6.1): fetch → analyse (vision + OCR + safety) → moderate → Meme Card → draft Tasks → critic
/// (→ one revision → recheck) → Review Queue.
/// Each step is persisted as it finishes, so a Curator (and later the Sandbox) can watch progress.
/// Moderation, critic, Tasks and media enhancement join as further steps.
/// </summary>
public sealed class MemePipeline(
    MemeUpDbContext db,
    SafeImageFetcher fetcher,
    IMediaStorage media,
    IImageEnhancer enhancer,
    IPromptLibrary prompts,
    [FromKeyedServices(AiFeature.MemeAnalysis)] IChatClient analysis,
    [FromKeyedServices(AiFeature.CardGeneration)] IChatClient cards,
    [FromKeyedServices(AiFeature.TaskGeneration)] IChatClient taskWriter,
    [FromKeyedServices(AiFeature.Critic)] IChatClient critic,
    TimeProvider clock)
{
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

            await StepAsync(run, "enhance", () => EnhanceAsync(meme, ct), ct);

            MemeAnalysis? analysed = null;
            await StepAsync(run, "analyze", async () =>
            {
                var image = await media.ReadAsync(meme.ImageUrl!, ct) ?? throw new PipelineStepException("The stored image is missing.");
                var prompt = PipelinePrompts.Analysis(prompts, meme.Attribution);
                prompt.Messages[^1].Contents.Add(new DataContent(image.Bytes, image.ContentType));

                analysed = (await analysis.GetObjectAsync<MemeAnalysis>(prompt, cancellationToken: ct)).Value;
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
                if (UntrustedText.LooksLikeInjection(analysed.Transcript) || UntrustedText.LooksLikeInjection(meme.Attribution))
                {
                    AddFlag(meme, "suspected-injection"); // may be a meme *about* AI; a Curator decides
                }

                return $"{analysed.Transcript.Length} chars of text";
            }, ct);

            // Moderation (#18) uses the safety assessment from the same vision call: no extra model cost.
            var rejected = false;
            await StepAsync(run, "moderate", () =>
            {
                var safety = analysed!.Safety;
                Activity.Current?.SetTag("memeup.moderation.category", safety.Category.ToString());
                Activity.Current?.SetTag("memeup.moderation.severity", safety.Severity.ToString());
                if (safety.Severity != SafetySeverity.None)
                {
                    AddFlag(meme, $"moderation:{safety.Severity.ToString().ToLowerInvariant()}:{safety.Category.ToString().ToLowerInvariant()}");
                }

                rejected = safety.Severity == SafetySeverity.High;
                return Task.FromResult<string?>(safety.Severity == SafetySeverity.None
                    ? "ok"
                    : $"{safety.Severity} {safety.Category}: {safety.Reason}");
            }, ct);

            if (rejected)
            {
                meme.Status = MemeStatus.Rejected; // never reaches the Review Queue, and no card is written
                Finish(run, PipelineRunStatus.Succeeded, error: null);
                await db.SaveChangesAsync(ct);
                return;
            }

            await StepAsync(run, "card", () => WriteCardAsync(meme, feedback: null, ct), ct);
            await StepAsync(run, "tasks", () => WriteTasksAsync(meme, feedback: null, ct), ct);

            // Critic (#20): a second model reviews card and tasks. One revision round at most; whatever is still
            // wrong goes to the Curator as notes, instead of models arguing in a loop.
            var verdict = await ReviewAsync(run, "critic", meme, ct);
            if (!verdict.Approve)
            {
                await StepAsync(run, "revise", async () =>
                {
                    if (verdict.ConcernsCard)
                    {
                        await WriteCardAsync(meme, verdict.Feedback(p => p.Target == "card"), ct);
                    }

                    // Tasks are rewritten when they had problems, and always after the card changed.
                    var taskFeedback = verdict.Feedback(p => p.Target.StartsWith("tasks[", StringComparison.Ordinal));
                    if (verdict.ConcernsCard || verdict.ConcernsTasks)
                    {
                        await WriteTasksAsync(meme, taskFeedback.Length > 0 ? taskFeedback : null, ct);
                    }

                    return $"{verdict.Problems.Count} problem(s) addressed";
                }, ct);

                verdict = await ReviewAsync(run, "recheck", meme, ct);
                if (!verdict.Approve)
                {
                    AddFlag(meme, "critic:unresolved");
                }
            }

            meme.CriticNotes = verdict.Problems;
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

    /// <summary>Stores the Enhanced Copy (ADR-0003). Idempotent: a retried run keeps the first result.</summary>
    private async Task<string?> EnhanceAsync(Meme meme, CancellationToken ct)
    {
        if (meme.OriginalImageUrl is not null)
        {
            return "already enhanced";
        }

        var original = await media.ReadAsync(meme.ImageUrl!, ct) ?? throw new PipelineStepException("The stored image is missing.");
        EnhancedImage enhanced;
        try
        {
            enhanced = await enhancer.EnhanceAsync(original.Bytes, ct);
        }
        catch (ImageDecodeException)
        {
            throw new PipelineStepException("The image could not be decoded.");
        }

        meme.OriginalImageUrl = meme.ImageUrl;
        if (enhanced.Bytes is not null)
        {
            using var stream = new MemoryStream(enhanced.Bytes, writable: false);
            var saved = await media.SaveImageAsync(stream, ct);
            meme.ImageUrl = saved.Media?.Url ?? throw new PipelineStepException($"The Enhanced Copy was not stored: {saved.Rejection}.");
        }

        return enhanced.Summary;
    }

    private async Task<string?> WriteCardAsync(Meme meme, string? feedback, CancellationToken ct)
    {
        var prompt = PipelinePrompts.Card(prompts, meme.Transcript, meme.Scene, meme.Attribution);
        if (feedback is not null)
        {
            prompt = PipelinePrompts.WithReviewerFeedback(prompt, feedback);
        }

        var card = await cards.GetObjectAsync<MemeCard>(prompt, extraChecks: PipelinePrompts.CardLeakCheck(prompt), cancellationToken: ct);
        meme.Card = card.Value;
        return $"CEFR {card.Value.CefrLevel}, {card.Value.Vocabulary.Count} vocabulary items" +
            (card.RepairRounds > 0 ? $", {card.RepairRounds} repair round(s)" : string.Empty);
    }

    private async Task<string?> WriteTasksAsync(Meme meme, string? feedback, CancellationToken ct)
    {
        var prompt = PipelinePrompts.Tasks(prompts, meme.Card!);
        if (feedback is not null)
        {
            prompt = PipelinePrompts.WithReviewerFeedback(prompt, feedback);
        }

        var generated = await taskWriter.GetObjectAsync<GeneratedTaskSet>(prompt, cancellationToken: ct);
        meme.DraftTasks = generated.Value.Tasks;
        return string.Join(", ", generated.Value.Tasks.GroupBy(t => t.Type).Select(g => $"{g.Count()} {g.Key}")) +
            (generated.RepairRounds > 0 ? $", {generated.RepairRounds} repair round(s)" : string.Empty);
    }

    private async Task<CriticVerdict> ReviewAsync(PipelineRun run, string stepName, Meme meme, CancellationToken ct)
    {
        CriticVerdict? verdict = null;
        await StepAsync(run, stepName, async () =>
        {
            var prompt = PipelinePrompts.Critic(prompts, meme.Transcript, meme.Scene, meme.Card!, meme.DraftTasks!);
            verdict = (await critic.GetObjectAsync<CriticVerdict>(prompt, cancellationToken: ct)).Value;
            Activity.Current?.SetTag("memeup.critic.approved", verdict.Approve);
            return verdict.Approve ? "approved" : $"{verdict.Problems.Count} problem(s): " + string.Join("; ", verdict.Problems.Select(p => $"{p.Target}: {p.Issue}"));
        }, ct);
        return verdict!;
    }

    private static void AddFlag(Meme meme, string flag)
    {
        if (!meme.Flags.Contains(flag))
        {
            meme.Flags = [.. meme.Flags, flag]; // reassign so EF sees the change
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
        services.AddOptions<ImageEnhancementOptions>().Bind(configuration.GetSection(ImageEnhancementOptions.SectionName));
        services.AddSingleton<IImageEnhancer, BasicImageEnhancer>();
        services.AddScoped<PipelineDispatcher>();
        services.AddScoped<Illustration.FallbackIllustrator>();
        services.AddScoped<MemePipeline>();
        return services;
    }
}
