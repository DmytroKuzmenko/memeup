using System.Security.Claims;

namespace MemeUp.Api.Infrastructure;

public static class LearnerClaims
{
    /// <summary>The Learner id from the authenticated principal (<c>sub</c> or name identifier).</summary>
    public static Guid GetLearnerId(this ClaimsPrincipal user)
    {
        ArgumentNullException.ThrowIfNull(user);

        var value = user.FindFirstValue("sub") ?? user.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(value, out var id)
            ? id
            : throw new InvalidOperationException("Authenticated principal has no Learner id claim.");
    }
}
