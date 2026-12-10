namespace MemeUp.Core.Accounts;

/// <summary>
/// One refresh token in a rotation family. Each use replaces it with a new token in the same family;
/// presenting an already-used token means it leaked, so the whole family is revoked.
/// Only a SHA-256 hash of the token is stored.
/// </summary>
public sealed class RefreshToken
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid AccountId { get; init; }

    /// <summary>All tokens descending from one sign-in share a family id.</summary>
    public Guid FamilyId { get; init; }

    public required string TokenHash { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset ExpiresAt { get; init; }

    /// <summary>Set when this token was exchanged for its successor.</summary>
    public DateTimeOffset? UsedAt { get; set; }

    public DateTimeOffset? RevokedAt { get; set; }
    public uint Version { get; set; }
}
