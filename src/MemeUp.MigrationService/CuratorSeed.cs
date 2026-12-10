using MemeUp.Core.Accounts;
using Microsoft.AspNetCore.Identity;

namespace MemeUp.MigrationService;

/// <summary>
/// Ensures the Curator role exists and, when Seed:Curator:Email/Password are configured, a Curator account.
/// Idempotent: never changes an existing account's password.
/// </summary>
internal static class CuratorSeed
{
    public static async Task<bool> SeedAsync(IServiceProvider services, IConfiguration configuration, TimeProvider clock)
    {
        var roles = services.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        if (!await roles.RoleExistsAsync(Roles.Curator).ConfigureAwait(false))
        {
            Ensure(await roles.CreateAsync(new IdentityRole<Guid>(Roles.Curator)).ConfigureAwait(false));
        }

        var email = configuration["Seed:Curator:Email"];
        var password = configuration["Seed:Curator:Password"];
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            return false;
        }

        var accounts = services.GetRequiredService<UserManager<Account>>();
        var curator = await accounts.FindByEmailAsync(email).ConfigureAwait(false);
        if (curator is null)
        {
            var now = clock.GetUtcNow();
            curator = new Account { Email = email, DisplayName = "Curator", EmailConfirmed = true, CreatedAt = now, RegisteredAt = now };
            curator.UserName = $"curator-{curator.Id:N}";
            Ensure(await accounts.CreateAsync(curator, password).ConfigureAwait(false));
        }

        if (!await accounts.IsInRoleAsync(curator, Roles.Curator).ConfigureAwait(false))
        {
            Ensure(await accounts.AddToRoleAsync(curator, Roles.Curator).ConfigureAwait(false));
        }

        return true;
    }

    private static void Ensure(IdentityResult result)
    {
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(
                "Curator seeding failed: " + string.Join(", ", result.Errors.Select(e => e.Code)));
        }
    }
}
