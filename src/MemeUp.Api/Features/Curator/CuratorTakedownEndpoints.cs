using System.Security.Claims;
using MemeUp.Api.Infrastructure;
using MemeUp.Core.Content;
using MemeUp.Core.Memes;
using MemeUp.Core.Persistence;
using MemeUp.Core.Storage;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace MemeUp.Api.Features.Curator;

public sealed record TakedownDto(
    Guid Id, Guid MemeId, TakedownReason Reason, string? Message, string? Contact, TakedownStatus Status,
    DateTimeOffset CreatedAt, DateTimeOffset? ResolvedAt, string? ResolutionNote,
    string? Attribution, string? SourceUrl, MemeStatus MemeStatus, bool MemeHidden);

public enum TakedownDecision
{
    /// <summary>The Meme is fine: show it again.</summary>
    Restore = 0,

    /// <summary>Take the Meme down for good: its Tasks go back to draft and its stored images are deleted.</summary>
    Remove = 1,
}

public sealed record ResolveTakedownRequest(TakedownDecision Decision, string? Note);

public sealed record ResolvedTakedownDto(Guid MemeId, TakedownDecision Decision, int ResolvedRequests);

/// <summary>Deciding on Takedown Requests. A decision is about the Meme, so it resolves all its open requests at once.</summary>
internal static class CuratorTakedownEndpoints
{
    public static async Task<Ok<List<TakedownDto>>> List(MemeUpDbContext db, TakedownStatus? status, CancellationToken ct)
    {
        var wanted = status ?? TakedownStatus.Open;
        var rows = await db.TakedownRequests.AsNoTracking()
            .Where(r => r.Status == wanted)
            .OrderBy(r => r.CreatedAt)
            .Take(200)
            .Join(db.Memes, r => r.MemeId, m => m.Id, (r, m) => new TakedownDto(
                r.Id, r.MemeId, r.Reason, r.Message, r.Contact, r.Status, r.CreatedAt, r.ResolvedAt, r.ResolutionNote,
                m.Attribution, m.SourceUrl, m.Status, m.HiddenAt != null))
            .ToListAsync(ct);

        return TypedResults.Ok(rows);
    }

    public static async Task<Results<Ok<ResolvedTakedownDto>, NotFound, ProblemHttpResult>> Resolve(
        Guid memeId, ResolveTakedownRequest request, ClaimsPrincipal user, MemeUpDbContext db, IMediaStorage media,
        HiddenMedia hiddenMedia, TimeProvider clock, CancellationToken ct)
    {
        var meme = await db.Memes.FirstOrDefaultAsync(m => m.Id == memeId, ct);
        if (meme is null)
        {
            return TypedResults.NotFound();
        }

        var open = await db.TakedownRequests.Where(r => r.MemeId == memeId && r.Status == TakedownStatus.Open).ToListAsync(ct);
        if (open.Count == 0)
        {
            return Problems.Create(StatusCodes.Status409Conflict, "no-open-takedown", "Nothing to decide",
                "This Meme has no open Takedown Request.");
        }

        var now = clock.GetUtcNow();
        var curatorId = user.GetLearnerId();
        var note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim();
        if (note is { Length: > 1000 })
        {
            note = note[..1000];
        }

        foreach (var takedown in open)
        {
            takedown.Status = request.Decision == TakedownDecision.Restore ? TakedownStatus.Restored : TakedownStatus.Removed;
            takedown.ResolvedBy = curatorId;
            takedown.ResolvedAt = now;
            takedown.ResolutionNote = note;
            takedown.Contact = null; // only needed to answer the reporter; not kept after the decision
        }

        string?[] images = [.. meme.StoredImages];
        if (request.Decision == TakedownDecision.Restore)
        {
            meme.HiddenAt = null;
        }
        else
        {
            meme.Status = MemeStatus.Removed;
            meme.HiddenAt ??= now;
        }

        if (!await db.TrySaveAsync(ct))
        {
            return CuratorProblems.VersionConflict();
        }

        if (request.Decision == TakedownDecision.Remove)
        {
            // Its Tasks leave the Curator's published content too (they were already out of the game while hidden).
            await db.Tasks.Where(t => t.MemeId == memeId).ExecuteUpdateAsync(s => s.SetProperty(t => t.Status, PublishStatus.Draft), ct);

            // Files are content-addressed: another Meme may use the same image.
            var stillUsed = await db.Memes.Where(m => m.Id != memeId && m.Status != MemeStatus.Removed)
                .Select(m => new[] { m.ImageUrl, m.OriginalImageUrl, m.FallbackImageUrl })
                .ToListAsync(ct);
            var inUse = stillUsed.SelectMany(u => u).ToHashSet(StringComparer.Ordinal);
            foreach (var url in images.OfType<string>().Where(u => !inUse.Contains(u)))
            {
                media.Delete(url);
            }
        }

        hiddenMedia.Forget(images);
        return TypedResults.Ok(new ResolvedTakedownDto(memeId, request.Decision, open.Count));
    }

    /// <summary>The image learners see (or the original), for Curators, including hidden Memes (the public media path refuses those).</summary>
    public static async Task<Results<FileContentHttpResult, NotFound>> Image(
        Guid memeId, bool? original, MemeUpDbContext db, IMediaStorage media, CancellationToken ct)
    {
        var urls = await db.Memes.Where(m => m.Id == memeId)
            .Select(m => new { m.ImageUrl, m.OriginalImageUrl, Shown = m.UseFallbackIllustration && m.FallbackImageUrl != null ? m.FallbackImageUrl : m.ImageUrl })
            .FirstOrDefaultAsync(ct);
        var url = original == true ? urls?.OriginalImageUrl ?? urls?.ImageUrl : urls?.Shown;
        var file = url is null ? null : await media.ReadAsync(url, ct);
        return file is { } f ? TypedResults.File(f.Bytes, f.ContentType) : TypedResults.NotFound();
    }
}
