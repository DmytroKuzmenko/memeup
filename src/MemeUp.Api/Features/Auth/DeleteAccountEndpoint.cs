using System.Security.Claims;
using MemeUp.Api.Infrastructure;
using MemeUp.Core.Accounts;
using MemeUp.Core.Persistence;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace MemeUp.Api.Features.Auth;

/// <param name="Confirm">Must be true: deleting cannot be undone.</param>
/// <param name="Password">Required for registered Accounts; Guests have none.</param>
public sealed record DeleteAccountRequest(bool Confirm, string? Password);

/// <summary>
/// Deletes the signed-in Learner's Account and everything stored about them. The Account always comes from the access
/// token, so nobody can name another one. What is deleted and what stays: docs/ACCOUNT-DELETION.md.
/// </summary>
internal static class DeleteAccountEndpoint
{
    public static async Task<Results<NoContent, ValidationProblem, ProblemHttpResult, UnauthorizedHttpResult>> Delete(
        DeleteAccountRequest request,
        ClaimsPrincipal user,
        UserManager<Account> accounts,
        SignInManager<Account> signIn,
        MemeUpDbContext db,
        CancellationToken ct)
    {
        var account = await accounts.FindByIdAsync(user.GetLearnerId().ToString());
        if (account is null)
        {
            return TypedResults.Unauthorized();
        }

        if (!request.Confirm)
        {
            return AuthProblems.Validation("confirm", "ConfirmationRequired");
        }

        if (await accounts.IsInRoleAsync(account, Roles.Curator))
        {
            return AuthProblems.CuratorAccount();
        }

        // A stolen session alone must not be enough. Wrong passwords count towards the sign-in lockout.
        if (!account.IsGuest)
        {
            var password = await signIn.CheckPasswordSignInAsync(account, request.Password ?? string.Empty, lockoutOnFailure: true);
            if (password.IsLockedOut)
            {
                return AuthProblems.AccountLocked();
            }

            if (!password.Succeeded)
            {
                return AuthProblems.Validation("password", "PasswordMismatch");
            }
        }

        await DeleteAsync(db, account.Id, ct);
        return TypedResults.NoContent();
    }

    private static Task DeleteAsync(MemeUpDbContext db, Guid accountId, CancellationToken ct) =>
        db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            await using var transaction = await db.Database.BeginTransactionAsync(ct);

            // A report still has to be decided by a Curator, or its Meme would stay hidden for good.
            // It is kept as if it had been sent anonymously: without the Learner's id, words and contact.
            await db.TakedownRequests
                .Where(r => r.ReporterId == accountId)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(r => r.ReporterId, (Guid?)null)
                    .SetProperty(r => r.Message, (string?)null)
                    .SetProperty(r => r.Contact, (string?)null), ct);

            // Every other table with a Learner's data cascades from the Account (AccountConfigurations).
            await db.Users.Where(a => a.Id == accountId).ExecuteDeleteAsync(ct);

            await transaction.CommitAsync(ct);
        });
}
