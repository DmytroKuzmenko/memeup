using System.Security.Claims;
using MemeUp.Api.Infrastructure;
using MemeUp.Core.Content;
using MemeUp.Core.Persistence;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace MemeUp.Api.Features.Game;

/// <summary>
/// A settled Task's explanation in another Explanation Language, so "Erklär's auf Deutsch" switches it in place.
/// Only after the Learner has completed the Task: before that it would give the answer away.
/// </summary>
internal static class ExplanationEndpoint
{
    public static async Task<Results<Ok<TaskExplanationDto>, NotFound>> Get(
        Guid taskId,
        ExplanationLanguage? language,
        ClaimsPrincipal user,
        MemeUpDbContext db,
        CancellationToken ct)
    {
        var learnerId = user.GetLearnerId();
        var settled = await db.TaskProgress.AnyAsync(p => p.TaskId == taskId && p.LearnerId == learnerId && p.IsCompleted, ct);
        var task = settled ? await db.Tasks.AsNoTracking().Where(PlayableTasks.Filter(db.Memes)).FirstOrDefaultAsync(t => t.Id == taskId, ct) : null;
        if (task is null)
        {
            return TypedResults.NotFound();
        }

        var chosen = language ?? ExplanationLanguage.En;
        return TypedResults.Ok(new TaskExplanationDto(task.ExplanationFor(chosen), await MemeExplanationAsync(db, task, chosen, ct)));
    }

    /// <summary>Why the Task's Meme is funny, from its Meme Card; null for Tasks a Curator wrote by hand.</summary>
    public static async Task<MemeExplanationDto?> MemeExplanationAsync(MemeUpDbContext db, TaskItem task, ExplanationLanguage language, CancellationToken ct)
    {
        if (task.MemeId is not { } memeId
            || await db.Memes.AsNoTracking().Where(m => m.Id == memeId).Select(m => m.Card).FirstOrDefaultAsync(ct) is not { } card)
        {
            return null;
        }

        var text = card.For(language);
        return new MemeExplanationDto(language, text.Translation, text.Humour, text.Kulturnotiz);
    }
}
