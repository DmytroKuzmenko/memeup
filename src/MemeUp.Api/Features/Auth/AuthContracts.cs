namespace MemeUp.Api.Features.Auth;

public sealed record AccountDto(Guid Id, string? Email, string? DisplayName, string PublicName, bool IsGuest, IReadOnlyList<string> Roles);

public sealed record AuthResponse(string AccessToken, DateTimeOffset AccessTokenExpiresAt, string RefreshToken, AccountDto Account);

public sealed record RegisterRequest(string Email, string Password, string? DisplayName);

public sealed record LoginRequest(string Email, string Password);

public sealed record RefreshRequest(string RefreshToken);

public sealed record PasswordRequirements(
    int MinLength, bool RequireLowercase, bool RequireUppercase, bool RequireDigit, bool RequireNonAlphanumeric, int RequiredUniqueChars);
