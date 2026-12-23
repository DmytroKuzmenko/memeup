using MemeUp.Core.Memes.Illustration;
using System.Security.Claims;
using System.Text.Json;
using MemeUp.AI.Structured;
using MemeUp.Api.Infrastructure;
using MemeUp.Core.Content;
using MemeUp.Core.Memes;
using MemeUp.Core.Persistence;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace MemeUp.Api.Features.Curator;

/// <param name="SourceUrl">The Meme Source link; null keeps the current one.</param>
/// <param name="Attribution">Who made it, e.g. "Loriot, Das Frühstücksei (1978)"; null keeps the current one.</param>
/// <param name="UseFallbackIllustration">Show learners the Fallback Illustration instead of the image; null keeps the choice.</param>
public sealed record EditDraftRequest(
    MemeCard Card, IReadOnlyList<GeneratedTask> DraftTasks, uint Version, string? SourceUrl = null, string? Attribution = null,
    bool? UseFallbackIllustration = null);

public sealed record CreateFallbackRequest(string? Caption);

/// <param name="Generated">True when an image model drew the scene; false for the plain typographic version.</param>
public sealed record FallbackIllustrationDto(string ImageUrl, string Caption, bool Generated, string Summary);

/// <param name="TaskIndexes">Which draft Tasks to keep (all when null).</param>
/// <param name="Publish">Publish the new Tasks right away, or keep them as drafts in the Level.</param>
public sealed record ApproveMemeRequest(Guid LevelId, IReadOnlyList<int>? TaskIndexes, bool Publish, uint Version);

public sealed record RejectMemeRequest(string? Note, uint Version);

public sealed record ApprovedMemeDto(Guid MemeId, Guid LevelId, IReadOnlyList<Guid> TaskIds);

/// <summary>
/// The Review Queue (ADR-0004): nothing the Pipeline produces reaches Learners until a Curator edits, approves or
/// rejects it here.
/// </summary>
internal static class CuratorReviewEndpoints
{
    public static async Task<Results<Ok<MemeDetailDto>, NotFound, ValidationProblem, ProblemHttpResult>> EditDraft(
        Guid memeId, EditDraftRequest request, ClaimsPrincipal user, MemeUpDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var meme = await db.Memes.FirstOrDefaultAsync(m => m.Id == memeId, ct);
        if (meme is null)
        {
            return TypedResults.NotFound();
        }

        if (meme.Status != MemeStatus.ReadyForReview)
        {
            return NotReviewable();
        }

        // Curator edits meet the same bar as model output, except that one good Task is enough.
        var errors = StructuredOutput.Validate(request.Card).Select(e => ("card", e)).ToList();
        if (request.DraftTasks is not { Count: > 0 })
        {
            errors.Add(("draftTasks", "keep at least one task."));
        }

        for (var i = 0; i < (request.DraftTasks?.Count ?? 0); i++)
        {
            errors.AddRange(request.DraftTasks![i].Validate().Select(e => ("draftTasks", $"[{i}] {e}")));
        }

        if (request.SourceUrl is not null && !MemeSource.IsValidUrl(request.SourceUrl))
        {
            errors.Add(("sourceUrl", "InvalidUrl"));
        }

        if (request.UseFallbackIllustration == true && meme.FallbackImageUrl is null)
        {
            errors.Add(("useFallbackIllustration", "NoFallbackIllustration"));
        }

        if (request.Attribution is { Length: > MemeSource.MaxAttributionLength })
        {
            errors.Add(("attribution", "TooLong"));
        }

        if (errors.Count > 0)
        {
            return CuratorProblems.Validation(errors.GroupBy(e => e.Item1).ToDictionary(g => g.Key, g => g.Select(e => e.Item2).ToArray()));
        }

        db.MemeEdits.Add(new MemeEdit
        {
            MemeId = meme.Id,
            CuratorId = user.GetLearnerId(),
            EditedAt = clock.GetUtcNow(),
            BeforeJson = Snapshot(meme.Card, meme.DraftTasks),
            AfterJson = Snapshot(request.Card, request.DraftTasks),
        });

        if (!db.ExpectVersion(meme, request.Version))

        {

            return CuratorProblems.VersionConflict();

        }

        meme.Card = request.Card;
        meme.DraftTasks = [.. request.DraftTasks!];
        if (request.SourceUrl is not null)
        {
            meme.SourceUrl = request.SourceUrl.Trim();
        }

        if (!string.IsNullOrWhiteSpace(request.Attribution))
        {
            meme.Attribution = request.Attribution.Trim();
        }

        if (request.UseFallbackIllustration is { } useFallback)
        {
            meme.UseFallbackIllustration = useFallback;
        }

        if (!await db.TrySaveAsync(ct))
        {
            return CuratorProblems.VersionConflict();
        }

        return TypedResults.Ok((await CuratorMemeEndpoints.LoadDetailAsync(db, memeId, ct))!);
    }

    public static async Task<Results<Ok<ApprovedMemeDto>, NotFound, ValidationProblem, ProblemHttpResult>> Approve(
        Guid memeId, ApproveMemeRequest request, ClaimsPrincipal user, MemeUpDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var meme = await db.Memes.FirstOrDefaultAsync(m => m.Id == memeId, ct);
        if (meme is null)
        {
            return TypedResults.NotFound();
        }

        if (meme.Status != MemeStatus.ReadyForReview || meme.DraftTasks is not { Count: > 0 })
        {
            return NotReviewable();
        }

        // ADR-0003: every Meme learners see links to its Meme Source.
        if (meme.SourceUrl is null)
        {
            return CuratorProblems.Validation(new Dictionary<string, string[]> { ["sourceUrl"] = ["Required"] });
        }

        if (!await db.Levels.AnyAsync(l => l.Id == request.LevelId, ct))
        {
            return CuratorProblems.Validation(new Dictionary<string, string[]> { ["levelId"] = ["NotFound"] });
        }

        var indexes = request.TaskIndexes ?? [.. Enumerable.Range(0, meme.DraftTasks.Count)];
        if (indexes.Count == 0 || indexes.Any(i => i < 0 || i >= meme.DraftTasks.Count) || indexes.Distinct().Count() != indexes.Count)
        {
            return CuratorProblems.Validation(new Dictionary<string, string[]> { ["taskIndexes"] = ["Invalid"] });
        }

        var siblings = await db.Tasks.Where(t => t.LevelId == request.LevelId).ToListAsync(ct);
        var next = CuratorPersistence.NextOrderIndex(siblings);
        var tasks = indexes.Select((draftIndex, i) =>
        {
            var task = meme.DraftTasks[draftIndex].ToTaskItem();
            task.LevelId = request.LevelId;
            task.MemeId = meme.Id;
            task.ImageUrl = meme.DisplayImageUrl;
            task.ImageSourceUrl = meme.SourceUrl;
            task.OrderIndex = next + i;
            task.Status = request.Publish ? PublishStatus.Published : PublishStatus.Draft;
            return task;
        }).ToList();
        db.Tasks.AddRange(tasks);

        if (!db.ExpectVersion(meme, request.Version))

        {

            return CuratorProblems.VersionConflict();

        }

        meme.Status = MemeStatus.Approved;
        meme.LevelId = request.LevelId;
        meme.ReviewedBy = user.GetLearnerId();
        meme.ReviewedAt = clock.GetUtcNow();

        if (!await db.TrySaveAsync(ct))
        {
            return CuratorProblems.VersionConflict();
        }

        return TypedResults.Ok(new ApprovedMemeDto(meme.Id, request.LevelId, [.. tasks.Select(t => t.Id)]));
    }

    public static async Task<Results<Ok<MemeDetailDto>, NotFound, ProblemHttpResult>> Reject(
        Guid memeId, RejectMemeRequest request, ClaimsPrincipal user, MemeUpDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var meme = await db.Memes.FirstOrDefaultAsync(m => m.Id == memeId, ct);
        if (meme is null)
        {
            return TypedResults.NotFound();
        }

        if (meme.Status is not (MemeStatus.ReadyForReview or MemeStatus.Failed))
        {
            return NotReviewable();
        }

        if (!db.ExpectVersion(meme, request.Version))

        {

            return CuratorProblems.VersionConflict();

        }

        meme.Status = MemeStatus.Rejected;
        meme.ReviewNote = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim()[..Math.Min(request.Note.Trim().Length, 1000)];
        meme.ReviewedBy = user.GetLearnerId();
        meme.ReviewedAt = clock.GetUtcNow();

        return await db.TrySaveAsync(ct)
            ? TypedResults.Ok((await CuratorMemeEndpoints.LoadDetailAsync(db, memeId, ct))!)
            : CuratorProblems.VersionConflict();
    }

    /// <summary>
    /// Makes a Fallback Illustration for a Meme in review and selects it. Synchronous: one image takes seconds, and
    /// only Curators call this. Replacing an earlier one keeps its file until no Meme uses it (content-addressed).
    /// </summary>
    public static async Task<Results<Ok<FallbackIllustrationDto>, NotFound, ValidationProblem, ProblemHttpResult>> CreateFallback(
        Guid memeId, CreateFallbackRequest request, MemeUpDbContext db, FallbackIllustrator illustrator, CancellationToken ct)
    {
        var meme = await db.Memes.FirstOrDefaultAsync(m => m.Id == memeId, ct);
        if (meme is null)
        {
            return TypedResults.NotFound();
        }

        if (meme.Status != MemeStatus.ReadyForReview)
        {
            return NotReviewable();
        }

        if (request.Caption is { Length: > FallbackIllustrator.MaxCaptionLength })
        {
            return CuratorProblems.Validation(new Dictionary<string, string[]> { ["caption"] = ["TooLong"] });
        }

        if (string.IsNullOrWhiteSpace(request.Caption) && string.IsNullOrWhiteSpace(meme.Transcript))
        {
            return CuratorProblems.Validation(new Dictionary<string, string[]> { ["caption"] = ["Required"] });
        }

        var result = await illustrator.CreateAsync(meme, request.Caption, ct);
        meme.FallbackImageUrl = result.ImageUrl;
        meme.UseFallbackIllustration = true;
        if (!await db.TrySaveAsync(ct))
        {
            return CuratorProblems.VersionConflict();
        }

        return TypedResults.Ok(new FallbackIllustrationDto(result.ImageUrl, result.Caption, result.Generated, result.Summary));
    }

    private static ProblemHttpResult NotReviewable() =>
        Problems.Create(StatusCodes.Status409Conflict, "not-reviewable", "Not in review",
            "Only a Meme that is ready for review can be edited or approved.");

    private static string Snapshot(MemeCard? card, IReadOnlyList<GeneratedTask>? tasks) =>
        JsonSerializer.Serialize(new { card, tasks }, StructuredOutput.JsonOptions);
}
