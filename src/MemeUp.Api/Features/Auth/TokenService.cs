using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using MemeUp.Core.Accounts;
using MemeUp.Core.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace MemeUp.Api.Features.Auth;

/// <summary>
/// Issues short-lived access tokens (JWT) and rotating refresh tokens.
/// Methods stage changes; callers save.
/// </summary>
internal sealed partial class TokenService(
    MemeUpDbContext db,
    UserManager<Account> accounts,
    IOptions<JwtOptions> options,
    TimeProvider clock,
    ILogger<TokenService> logger)
{
    private static readonly JsonWebTokenHandler Handler = new();
    private readonly JwtOptions _options = options.Value;

    /// <summary>Issues tokens for a new sign-in (new family) or a rotation (existing family).</summary>
    public async Task<AuthResponse> IssueAsync(Account account, Guid? familyId = null)
    {
        var now = clock.GetUtcNow();
        var roles = await accounts.GetRolesAsync(account);
        var accessExpires = now + _options.AccessTokenLifetime;

        var claims = new Dictionary<string, object>
        {
            [JwtRegisteredClaimNames.Sub] = account.Id.ToString(),
            [JwtRegisteredClaimNames.Jti] = Guid.NewGuid().ToString(),
            ["name"] = account.PublicName,
            ["is_guest"] = account.IsGuest,
        };
        if (roles.Count > 0)
        {
            claims["role"] = roles.ToArray();
        }

        var accessToken = Handler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = _options.Issuer,
            Audience = _options.Audience,
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = accessExpires.UtcDateTime,
            Claims = claims,
            SigningCredentials = new SigningCredentials(SigningKey(_options), SecurityAlgorithms.HmacSha256),
        });

        var rawRefresh = Base64UrlEncoder.Encode(RandomNumberGenerator.GetBytes(32));
        db.RefreshTokens.Add(new RefreshToken
        {
            AccountId = account.Id,
            FamilyId = familyId ?? Guid.CreateVersion7(),
            TokenHash = Hash(rawRefresh),
            CreatedAt = now,
            ExpiresAt = now + _options.RefreshTokenLifetime,
        });

        return new AuthResponse(accessToken, accessExpires, rawRefresh, ToDto(account, roles));
    }

    /// <summary>
    /// Exchanges a refresh token for a new pair. A token presented twice means it was copied:
    /// the whole family is revoked and the caller must sign in again.
    /// </summary>
    public async Task<AuthResponse?> RotateAsync(string rawRefreshToken, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var hash = Hash(rawRefreshToken);
        var stored = await db.RefreshTokens.FirstOrDefaultAsync(t => t.TokenHash == hash, ct);
        if (stored is null || stored.RevokedAt is not null || stored.ExpiresAt <= now)
        {
            return null;
        }

        if (stored.UsedAt is not null)
        {
            LogReuseDetected(logger, stored.AccountId, stored.FamilyId);
            await RevokeFamilyAsync(stored.FamilyId, ct);
            return null;
        }

        var account = await accounts.FindByIdAsync(stored.AccountId.ToString());
        if (account is null || await accounts.IsLockedOutAsync(account))
        {
            return null;
        }

        stored.UsedAt = now;
        var response = await IssueAsync(account, stored.FamilyId);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Another request used this token at the same moment (xmin changed): treat as reuse.
            return null;
        }

        return response;
    }

    /// <summary>Revokes the family of the given token, if it exists (sign-out).</summary>
    public async Task RevokeAsync(string rawRefreshToken, CancellationToken ct)
    {
        var hash = Hash(rawRefreshToken);
        var familyId = await db.RefreshTokens
            .Where(t => t.TokenHash == hash)
            .Select(t => (Guid?)t.FamilyId)
            .FirstOrDefaultAsync(ct);

        if (familyId is { } id)
        {
            await RevokeFamilyAsync(id, ct);
        }
    }

    /// <summary>Revokes every active token of an Account, e.g. after its claims changed.</summary>
    public Task RevokeAllAsync(Guid accountId, CancellationToken ct) =>
        db.RefreshTokens
            .Where(t => t.AccountId == accountId && t.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, clock.GetUtcNow()), ct);

    public static AccountDto ToDto(Account account, IList<string> roles) =>
        new(account.Id, account.Email, account.DisplayName, account.PublicName, account.IsGuest, [.. roles]);

    public static SymmetricSecurityKey SigningKey(JwtOptions options) => new(Encoding.UTF8.GetBytes(options.SigningKey));

    private Task<int> RevokeFamilyAsync(Guid familyId, CancellationToken ct) =>
        db.RefreshTokens
            .Where(t => t.FamilyId == familyId && t.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, clock.GetUtcNow()), ct);

    private static string Hash(string rawToken) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(rawToken)));

    [LoggerMessage(Level = LogLevel.Warning, Message = "Refresh token reuse detected for account {AccountId}; revoked family {FamilyId}")]
    private static partial void LogReuseDetected(ILogger logger, Guid accountId, Guid familyId);
}
