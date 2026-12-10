using MemeUp.Api.Infrastructure;
using Microsoft.AspNetCore.Http.HttpResults;

namespace MemeUp.Api.Features.Curator;

internal static class CuratorProblems
{
    public static ProblemHttpResult VersionConflict() =>
        Problems.Create(StatusCodes.Status409Conflict, "version-conflict", "Edited by someone else",
            "This item changed since you loaded it. Reload and apply your changes again.");

    public static ProblemHttpResult UnpublishFirst() =>
        Problems.Create(StatusCodes.Status409Conflict, "unpublish-first", "Item is published",
            "Unpublish it before deleting. Deleting also deletes Learner progress on it.");

    public static ProblemHttpResult LevelHasNoPublishedTasks() =>
        Problems.Create(StatusCodes.Status409Conflict, "level-has-no-published-tasks", "Nothing to play",
            "Publish at least one task in this level first.");

    public static ProblemHttpResult OrderMismatch() =>
        Problems.Create(StatusCodes.Status400BadRequest, "order-mismatch", "Incomplete order",
            "The order must list every item exactly once.");

    public static ProblemHttpResult MediaRejected(int status, string type, string detail) =>
        Problems.Create(status, type, "Upload rejected", detail);

    public static ValidationProblem Validation(IReadOnlyDictionary<string, string[]> errors) =>
        TypedResults.ValidationProblem(errors, type: Problems.TypePrefix + "validation");
}
