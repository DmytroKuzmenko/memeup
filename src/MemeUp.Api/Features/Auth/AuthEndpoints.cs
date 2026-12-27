using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using MemeUp.Api.Infrastructure;
using MemeUp.Core.Accounts;
using MemeUp.Core.Persistence;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace MemeUp.Api.Features.Auth;

public static class AuthEndpoints
{
    public const string RateLimitPolicy = "auth";
    private const int DisplayNameMaxLength = 64;
    private static readonly EmailAddressAttribute EmailFormat = new();

    public static RouteGroupBuilder MapAuthEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);

        var auth = api.MapGroup("/auth").WithTags("Auth").AddEndpointFilter<NoStoreFilter>();

        auth.MapPost("/guest", CreateGuest).RequireRateLimiting(RateLimitPolicy).WithName("CreateGuest");
        auth.MapPost("/register", Register).RequireRateLimiting(RateLimitPolicy).WithName("Register");
        auth.MapPost("/login", Login).RequireRateLimiting(RateLimitPolicy).WithName("Login");
        auth.MapPost("/refresh", Refresh).RequireRateLimiting(RateLimitPolicy).WithName("RefreshToken");
        auth.MapPost("/logout", Logout).WithName("Logout");
        auth.MapGet("/me", Me).RequireAuthorization().WithName("GetMe");
        auth.MapPost("/complete-registration", CompleteRegistration)
            .RequireAuthorization().RequireRateLimiting(RateLimitPolicy).WithName("CompleteRegistration");
        auth.MapPost("/delete-account", DeleteAccountEndpoint.Delete)
            .RequireAuthorization().RequireRateLimiting(RateLimitPolicy).WithName("DeleteAccount");
        auth.MapGet("/password-requirements", GetPasswordRequirements).WithName("GetPasswordRequirements");

        return api;
    }

    /// <summary>Starts playing without signing up. The Guest can later complete registration and keep progress.</summary>
    private static async Task<Results<Ok<AuthResponse>, ValidationProblem>> CreateGuest(
        UserManager<Account> accounts, TokenService tokens, MemeUpDbContext db, TimeProvider clock)
    {
        var guest = new Account { IsGuest = true, CreatedAt = clock.GetUtcNow() };
        guest.UserName = $"guest-{guest.Id:N}";

        var created = await accounts.CreateAsync(guest);
        if (!created.Succeeded)
        {
            return AuthProblems.Validation(created.Errors);
        }

        var response = await tokens.IssueAsync(guest);
        await db.SaveChangesAsync();
        return TypedResults.Ok(response);
    }

    private static async Task<Results<Ok<AuthResponse>, ValidationProblem, ProblemHttpResult>> Register(
        RegisterRequest request, UserManager<Account> accounts, TokenService tokens, MemeUpDbContext db, TimeProvider clock)
    {
        if (Validate(request.Email, request.DisplayName) is { } invalid)
        {
            return invalid;
        }

        if (await accounts.FindByEmailAsync(request.Email) is not null)
        {
            return AuthProblems.EmailTaken();
        }

        var now = clock.GetUtcNow();
        var account = new Account
        {
            Email = request.Email.Trim(),
            DisplayName = Clean(request.DisplayName),
            CreatedAt = now,
            RegisteredAt = now,
        };
        account.UserName = $"learner-{account.Id:N}";

        IdentityResult created;
        try
        {
            created = await accounts.CreateAsync(account, request.Password);
        }
        catch (DbUpdateException)
        {
            return AuthProblems.EmailTaken(); // lost a race on the unique email index
        }

        if (!created.Succeeded)
        {
            return AuthProblems.Validation(created.Errors);
        }

        var response = await tokens.IssueAsync(account);
        await db.SaveChangesAsync();
        return TypedResults.Ok(response);
    }

    private static async Task<Results<Ok<AuthResponse>, ProblemHttpResult>> Login(
        LoginRequest request, UserManager<Account> accounts, SignInManager<Account> signIn, TokenService tokens, MemeUpDbContext db)
    {
        var account = string.IsNullOrWhiteSpace(request.Email) ? null : await accounts.FindByEmailAsync(request.Email);
        if (account is null)
        {
            return AuthProblems.InvalidCredentials();
        }

        var result = await signIn.CheckPasswordSignInAsync(account, request.Password ?? string.Empty, lockoutOnFailure: true);
        if (result.IsLockedOut)
        {
            return AuthProblems.AccountLocked();
        }

        if (!result.Succeeded)
        {
            return AuthProblems.InvalidCredentials();
        }

        var response = await tokens.IssueAsync(account);
        await db.SaveChangesAsync();
        return TypedResults.Ok(response);
    }

    private static async Task<Results<Ok<AuthResponse>, ProblemHttpResult>> Refresh(
        RefreshRequest request, TokenService tokens, CancellationToken ct)
    {
        var response = string.IsNullOrWhiteSpace(request.RefreshToken) ? null : await tokens.RotateAsync(request.RefreshToken, ct);
        return response is null ? AuthProblems.InvalidRefreshToken() : TypedResults.Ok(response);
    }

    /// <summary>Signs out this device by revoking its refresh token family. Idempotent.</summary>
    private static async Task<NoContent> Logout(RefreshRequest request, TokenService tokens, CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(request.RefreshToken))
        {
            await tokens.RevokeAsync(request.RefreshToken, ct);
        }

        return TypedResults.NoContent();
    }

    private static async Task<Results<Ok<AccountDto>, UnauthorizedHttpResult>> Me(ClaimsPrincipal user, UserManager<Account> accounts)
    {
        var account = await accounts.FindByIdAsync(user.GetLearnerId().ToString());
        return account is null
            ? TypedResults.Unauthorized()
            : TypedResults.Ok(TokenService.ToDto(account, await accounts.GetRolesAsync(account)));
    }

    /// <summary>
    /// Turns the signed-in Guest into a registered Learner. The Account id does not change, so all progress stays.
    /// Previous (guest) sessions are revoked because their tokens still say is_guest=true.
    /// </summary>
    private static async Task<Results<Ok<AuthResponse>, ValidationProblem, ProblemHttpResult, UnauthorizedHttpResult>> CompleteRegistration(
        RegisterRequest request,
        ClaimsPrincipal user,
        UserManager<Account> accounts,
        TokenService tokens,
        MemeUpDbContext db,
        TimeProvider clock,
        CancellationToken ct)
    {
        var account = await accounts.FindByIdAsync(user.GetLearnerId().ToString());
        if (account is null)
        {
            return TypedResults.Unauthorized();
        }

        if (!account.IsGuest)
        {
            return AuthProblems.NotAGuest();
        }

        if (Validate(request.Email, request.DisplayName) is { } invalid)
        {
            return invalid;
        }

        if (await accounts.FindByEmailAsync(request.Email) is not null)
        {
            return AuthProblems.EmailTaken();
        }

        account.Email = request.Email.Trim();
        account.NormalizedEmail = accounts.NormalizeEmail(account.Email);
        account.DisplayName = Clean(request.DisplayName);
        account.IsGuest = false;
        account.RegisteredAt = clock.GetUtcNow();

        IdentityResult result;
        try
        {
            // Validates the password and saves all Account changes in one update.
            result = await accounts.AddPasswordAsync(account, request.Password);
        }
        catch (DbUpdateException)
        {
            return AuthProblems.EmailTaken();
        }

        if (!result.Succeeded)
        {
            return AuthProblems.Validation(result.Errors);
        }

        await tokens.RevokeAllAsync(account.Id, ct);
        var response = await tokens.IssueAsync(account);
        await db.SaveChangesAsync(ct);
        return TypedResults.Ok(response);
    }

    private static Ok<PasswordRequirements> GetPasswordRequirements(IOptions<IdentityOptions> identity)
    {
        var p = identity.Value.Password;
        return TypedResults.Ok(new PasswordRequirements(
            p.RequiredLength, p.RequireLowercase, p.RequireUppercase, p.RequireDigit, p.RequireNonAlphanumeric, p.RequiredUniqueChars));
    }

    private static ValidationProblem? Validate(string? email, string? displayName)
    {
        if (string.IsNullOrWhiteSpace(email) || !EmailFormat.IsValid(email.Trim()))
        {
            return AuthProblems.Validation("email", "InvalidEmail");
        }

        if (displayName is { Length: > DisplayNameMaxLength })
        {
            return AuthProblems.Validation("displayName", "DisplayNameTooLong");
        }

        return null;
    }

    private static string? Clean(string? displayName) =>
        string.IsNullOrWhiteSpace(displayName) ? null : displayName.Trim();
}
