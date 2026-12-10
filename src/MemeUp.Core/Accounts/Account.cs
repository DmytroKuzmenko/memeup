using Microsoft.AspNetCore.Identity;

namespace MemeUp.Core.Accounts;

/// <summary>
/// The sign-in identity behind a Learner (and, with the Curator role, a Curator).
/// A Guest is an Account without email or password; completing registration keeps the same id, so progress stays.
/// </summary>
public sealed class Account : IdentityUser<Guid>
{
    public Account() => Id = Guid.CreateVersion7();

    /// <summary>Name shown on the leaderboard. Never derived from the email.</summary>
    public string? DisplayName { get; set; }

    public bool IsGuest { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? RegisteredAt { get; set; }

    /// <summary>Public name, falling back to a stable pseudonym such as "Gast 4F2A".</summary>
    public string PublicName => !string.IsNullOrWhiteSpace(DisplayName) ? DisplayName : PseudonymFor(Id, IsGuest);

    public static string PseudonymFor(Guid id, bool isGuest) =>
        $"{(isGuest ? "Gast" : "Learner")} {id.ToString("N")[^4..].ToUpperInvariant()}";
}
