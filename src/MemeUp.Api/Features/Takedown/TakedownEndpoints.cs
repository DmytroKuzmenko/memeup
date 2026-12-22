using System.Security.Claims;
using MemeUp.Api.Infrastructure;
using MemeUp.Core.Memes;
using MemeUp.Core.Persistence;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace MemeUp.Api.Features.Takedown;

public sealed record ReportMemeRequest(TakedownReason Reason, string? Message, string? Contact);

/// <summary>
/// "Melden / Entfernen" (ADR-0003): anyone can report a Meme, signed in or not, and it is hidden at once until a
/// Curator decides. Hiding first is deliberate: a wrongly hidden Meme costs a little content for a while, a
/// rights holder kept waiting costs trust. The rate limit keeps one client from hiding everything.
/// </summary>
public static class TakedownEndpoints
{
    public const string RateLimitPolicy = "takedown";

    public static RouteGroupBuilder MapTakedownEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapPost("/memes/{memeId:guid}/takedown", Report)
            .AllowAnonymous()
            .RequireRateLimiting(RateLimitPolicy)
            .AddEndpointFilter<NoStoreFilter>()
            .WithTags("Takedown")
            .WithName("ReportMeme");
        return api;
    }

    internal static async Task<Results<Accepted, NotFound, ValidationProblem>> Report(
        Guid memeId, ReportMemeRequest request, ClaimsPrincipal user, MemeUpDbContext db, HiddenMedia hiddenMedia,
        TimeProvider clock, CancellationToken ct)
    {
        var errors = new Dictionary<string, string[]>();
        if (!Enum.IsDefined(request.Reason))
        {
            errors["reason"] = ["Invalid"];
        }

        if (request.Message is { Length: > TakedownRequest.MaxMessageLength })
        {
            errors["message"] = ["TooLong"];
        }

        if (request.Contact is { Length: > TakedownRequest.MaxContactLength })
        {
            errors["contact"] = ["TooLong"];
        }

        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors, type: Problems.TypePrefix + "validation");
        }

        // Only what learners can see can be reported; everything else is not public and stays not found.
        var meme = await db.Memes.FirstOrDefaultAsync(m => m.Id == memeId && m.Status == MemeStatus.Approved, ct);
        if (meme is null)
        {
            return TypedResults.NotFound();
        }

        db.TakedownRequests.Add(new TakedownRequest
        {
            MemeId = meme.Id,
            Reason = request.Reason,
            Message = Normalize(request.Message),
            Contact = Normalize(request.Contact),
            ReporterId = user.Identity?.IsAuthenticated == true ? user.GetLearnerId() : null,
        });

        meme.HiddenAt ??= clock.GetUtcNow();
        await db.SaveChangesAsync(ct);
        hiddenMedia.Forget(meme.ImageUrl, meme.OriginalImageUrl);

        return TypedResults.Accepted((string?)null);
    }

    private static string? Normalize(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}
