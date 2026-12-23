using System.Globalization;
using MemeUp.Api.Infrastructure;
using Microsoft.AspNetCore.Http.HttpResults;

namespace MemeUp.Api.Features.Game;

internal static class GameProblems
{
    public static ProblemHttpResult LevelLocked() =>
        Problem(StatusCodes.Status403Forbidden, "level-locked", "Level is locked", "Complete the previous levels first.");

    public static ProblemHttpResult LevelEmpty() =>
        Problem(StatusCodes.Status409Conflict, "level-empty", "Level has no tasks", "This level has no published tasks yet.");

    public static ProblemHttpResult LevelNotCompleted() =>
        Problem(StatusCodes.Status409Conflict, "level-not-completed", "Level not completed", "Only a completed level can be replayed.");

    public static ProblemHttpResult ReplayCooldown(HttpContext http, TimeSpan remaining)
    {
        http.Response.Headers.RetryAfter = Math.Ceiling(remaining.TotalSeconds).ToString(CultureInfo.InvariantCulture);
        return Problem(StatusCodes.Status429TooManyRequests, "replay-cooldown", "Replay cooldown", "Wait a moment before replaying this level.");
    }

    public static ProblemHttpResult AttemptNotFound() =>
        Problem(StatusCodes.Status404NotFound, "attempt-not-found", "Attempt not found", "The attempt token is unknown.");

    public static ProblemHttpResult AttemptMismatch() =>
        Problem(StatusCodes.Status409Conflict, "attempt-mismatch", "Attempt does not match task", "The attempt token belongs to a different task.");

    public static ProblemHttpResult AttemptFinalized() =>
        Problem(StatusCodes.Status409Conflict, "attempt-finalized", "Attempt already submitted", "Request the next task to get a new attempt.");

    public static ProblemHttpResult InvalidAnswer(string detail) =>
        Problem(StatusCodes.Status422UnprocessableEntity, "invalid-answer", "Invalid answer", detail);

    public static ProblemHttpResult AiRateLimited(HttpContext http)
    {
        http.Response.Headers.RetryAfter = "60";
        return Problem(StatusCodes.Status429TooManyRequests, "ai-rate-limited", "Too many AI requests", "Take a short break; AI grading is available again in a minute.");
    }

    private static ProblemHttpResult Problem(int status, string type, string title, string detail) =>
        Problems.Create(status, type, title, detail);
}
