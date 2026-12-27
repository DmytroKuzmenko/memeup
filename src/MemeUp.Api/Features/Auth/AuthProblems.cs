using MemeUp.Api.Infrastructure;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;

namespace MemeUp.Api.Features.Auth;

internal static class AuthProblems
{
    public static ProblemHttpResult InvalidCredentials() =>
        Problems.Create(StatusCodes.Status401Unauthorized, "invalid-credentials", "Invalid credentials", "Email or password is incorrect.");

    public static ProblemHttpResult AccountLocked() =>
        Problems.Create(StatusCodes.Status429TooManyRequests, "account-locked", "Account temporarily locked", "Too many failed sign-in attempts. Try again in a few minutes.");

    public static ProblemHttpResult InvalidRefreshToken() =>
        Problems.Create(StatusCodes.Status401Unauthorized, "invalid-refresh-token", "Session expired", "Sign in again.");

    public static ProblemHttpResult EmailTaken() =>
        Problems.Create(StatusCodes.Status409Conflict, "email-taken", "Email already registered", "An account with this email already exists.");

    public static ProblemHttpResult NotAGuest() =>
        Problems.Create(StatusCodes.Status409Conflict, "not-a-guest", "Already registered", "Only guest accounts can complete registration.");

    public static ProblemHttpResult CuratorAccount() =>
        Problems.Create(StatusCodes.Status409Conflict, "curator-account", "Curator account", "A Curator's account cannot be deleted here.");

    /// <summary>Validation errors keyed by field, with Identity's error codes so the client can translate them.</summary>
    public static ValidationProblem Validation(IEnumerable<IdentityError> errors) =>
        TypedResults.ValidationProblem(
            errors.GroupBy(e => FieldFor(e.Code)).ToDictionary(g => g.Key, g => g.Select(e => e.Code).ToArray()),
            type: Problems.TypePrefix + "validation");

    public static ValidationProblem Validation(string field, string code) =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]> { [field] = [code] }, type: Problems.TypePrefix + "validation");

    private static string FieldFor(string code) => code switch
    {
        _ when code.StartsWith("Password", StringComparison.Ordinal) => "password",
        _ when code.Contains("Email", StringComparison.Ordinal) => "email",
        _ => "account",
    };
}
