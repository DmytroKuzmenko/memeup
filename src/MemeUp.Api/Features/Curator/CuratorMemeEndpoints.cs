using System.Security.Claims;
using MemeUp.Api.Infrastructure;
using MemeUp.Core.Memes;
using MemeUp.Core.Persistence;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace MemeUp.Api.Features.Curator;

public sealed record SubmitMemeRequest(string? SourceUrl, string? ImageUrl, string? Attribution);

public sealed record MemeSummaryDto(
    Guid Id, MemeStatus Status, string? ImageUrl, string? SourceUrl, string? Attribution, string? CefrLevel, IReadOnlyList<string> Flags,
    DateTimeOffset CreatedAt);

public sealed record PipelineStepDto(
    string Name, PipelineStepStatus Status, DateTimeOffset StartedAt, DateTimeOffset? FinishedAt, string? Detail, string? Error);

public sealed record PipelineRunDto(
    Guid Id, PipelineRunStatus Status, int Attempts, DateTimeOffset CreatedAt, DateTimeOffset? StartedAt, DateTimeOffset? FinishedAt,
    string? Error, IReadOnlyList<PipelineStepDto> Steps);

public sealed record MemeDetailDto(
    Guid Id, MemeStatus Status, string? ImageUrl, string? OriginalImageUrl, string? FallbackImageUrl, bool UseFallbackIllustration, string? SourceUrl, string? Attribution, string? Transcript, string? Scene,
    MemeCard? Card, IReadOnlyList<GeneratedTask>? DraftTasks, IReadOnlyList<CriticProblem>? CriticNotes, IReadOnlyList<string> Flags,
    Guid? LevelId, string? ReviewNote, DateTimeOffset? HiddenAt, PipelineRunDto? LatestRun, uint Version);

/// <summary>Submitting Memes to the Pipeline and following their Pipeline Runs.</summary>
internal static class CuratorMemeEndpoints
{
    public static async Task<Results<Accepted<MemeSummaryDto>, ValidationProblem>> Submit(
        SubmitMemeRequest request, ClaimsPrincipal user, MemeUpDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var errors = new Dictionary<string, string[]>();
        var hasSource = !string.IsNullOrWhiteSpace(request.SourceUrl);
        var hasImage = !string.IsNullOrWhiteSpace(request.ImageUrl);
        if (!hasSource && !hasImage)
        {
            errors["sourceUrl"] = ["SourceOrImageRequired"];
        }

        if (hasSource && !MemeSource.IsValidUrl(request.SourceUrl))
        {
            errors["sourceUrl"] = ["InvalidUrl"];
        }

        if (hasImage && !request.ImageUrl!.StartsWith("/media/", StringComparison.Ordinal))
        {
            errors["imageUrl"] = ["MustBeUploadedMedia"];
        }

        if (request.Attribution is { Length: > MemeSource.MaxAttributionLength })
        {
            errors["attribution"] = ["TooLong"];
        }

        if (errors.Count > 0)
        {
            return CuratorProblems.Validation(errors);
        }

        var meme = new Meme
        {
            SourceUrl = hasSource ? request.SourceUrl!.Trim() : null,
            ImageUrl = hasImage ? request.ImageUrl : null,
            Attribution = string.IsNullOrWhiteSpace(request.Attribution) ? null : request.Attribution.Trim(),
            SubmittedBy = user.GetLearnerId(),
        };
        db.Memes.Add(meme);
        db.PipelineRuns.Add(new PipelineRun { MemeId = meme.Id, CreatedAt = clock.GetUtcNow() });
        await db.SaveChangesAsync(ct);

        return TypedResults.Accepted($"/api/curator/memes/{meme.Id}", ToSummary(meme));
    }

    public static async Task<Ok<List<MemeSummaryDto>>> List(MemeUpDbContext db, CancellationToken ct, MemeStatus? status = null)
    {
        var memes = await db.Memes.AsNoTracking()
            .Where(m => status == null || m.Status == status)
            .OrderByDescending(m => m.CreatedAt)
            .Take(200)
            .ToListAsync(ct);
        return TypedResults.Ok(memes.Select(ToSummary).ToList());
    }

    public static async Task<Results<Ok<MemeDetailDto>, NotFound>> Get(Guid memeId, MemeUpDbContext db, CancellationToken ct) =>
        await LoadDetailAsync(db, memeId, ct) is { } detail ? TypedResults.Ok(detail) : TypedResults.NotFound();

    public static async Task<MemeDetailDto?> LoadDetailAsync(MemeUpDbContext db, Guid memeId, CancellationToken ct)
    {
        var meme = await db.Memes.AsNoTracking().FirstOrDefaultAsync(m => m.Id == memeId, ct);
        if (meme is null)
        {
            return null;
        }

        var run = await db.PipelineRuns.AsNoTracking()
            .Where(r => r.MemeId == memeId)
            .OrderByDescending(r => r.CreatedAt)
            .FirstOrDefaultAsync(ct);

        return new MemeDetailDto(
            meme.Id, meme.Status, meme.ImageUrl, meme.OriginalImageUrl, meme.FallbackImageUrl, meme.UseFallbackIllustration, meme.SourceUrl, meme.Attribution, meme.Transcript, meme.Scene, meme.Card,
            meme.DraftTasks, meme.CriticNotes, meme.Flags, meme.LevelId, meme.ReviewNote, meme.HiddenAt, run is null ? null : ToDto(run), meme.Version);
    }

    /// <summary>Queues a new Pipeline Run for a Meme whose last run failed.</summary>
    public static async Task<Results<Accepted<MemeSummaryDto>, NotFound, ProblemHttpResult>> Retry(
        Guid memeId, MemeUpDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var meme = await db.Memes.FirstOrDefaultAsync(m => m.Id == memeId, ct);
        if (meme is null)
        {
            return TypedResults.NotFound();
        }

        if (meme.Status != MemeStatus.Failed)
        {
            return Problems.Create(StatusCodes.Status409Conflict, "not-failed", "Nothing to retry", "Only a Meme whose Pipeline Run failed can be retried.");
        }

        meme.Status = MemeStatus.Processing;
        db.PipelineRuns.Add(new PipelineRun { MemeId = meme.Id, CreatedAt = clock.GetUtcNow() });
        await db.SaveChangesAsync(ct);
        return TypedResults.Accepted($"/api/curator/memes/{meme.Id}", ToSummary(meme));
    }

    private static MemeSummaryDto ToSummary(Meme m) =>
        new(m.Id, m.Status, m.ImageUrl, m.SourceUrl, m.Attribution, m.Card?.CefrLevel, m.Flags, m.CreatedAt);

    private static PipelineRunDto ToDto(PipelineRun r) =>
        new(r.Id, r.Status, r.Attempts, r.CreatedAt, r.StartedAt, r.FinishedAt, r.Error,
            [.. r.Steps.Select(s => new PipelineStepDto(s.Name, s.Status, s.StartedAt, s.FinishedAt, s.Detail, s.Error))]);
}
