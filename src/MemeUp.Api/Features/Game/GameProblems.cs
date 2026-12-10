using System.Globalization;
using Microsoft.AspNetCore.Http.HttpResults;

namespace MemeUp.Api.Features.Game;

/// <summary>RFC 9457 problem responses with stable <c>type</c> values the web client can switch on.</summary>
internal static class GameProblems
{
    private const string TypePrefix = "https://memeup.de/problems/";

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

    private static ProblemHttpResult Problem(int status, string type, string title, string detail) =>
        TypedResults.Problem(detail: detail, statusCode: status, title: title, type: TypePrefix + type);
}
