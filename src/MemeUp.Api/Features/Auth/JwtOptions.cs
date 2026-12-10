using System.ComponentModel.DataAnnotations;

namespace MemeUp.Api.Features.Auth;

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    [Required]
    public string Issuer { get; set; } = "memeup";

    [Required]
    public string Audience { get; set; } = "memeup-web";

    /// <summary>HMAC-SHA256 key. At least 32 characters; production supplies it via environment variable.</summary>
    [Required, MinLength(32)]
    public string SigningKey { get; set; } = string.Empty;

    /// <summary>Short-lived, so a leaked access token is useful only briefly.</summary>
    public TimeSpan AccessTokenLifetime { get; set; } = TimeSpan.FromMinutes(15);

    public TimeSpan RefreshTokenLifetime { get; set; } = TimeSpan.FromDays(30);
}
