using MemeUp.Core.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace MemeUp.Core.Accounts;

public static class IdentitySetup
{
    /// <summary>
    /// Identity stores and the account policy shared by the API and the migration service (Curator seeding).
    /// Password rules follow NIST SP 800-63B: length matters, composition rules do not.
    /// </summary>
    public static IdentityBuilder AddMemeUpIdentityCore(this IServiceCollection services) =>
        services
            .AddIdentityCore<Account>(o =>
            {
                o.Password.RequiredLength = 8;
                o.Password.RequireDigit = false;
                o.Password.RequireLowercase = false;
                o.Password.RequireUppercase = false;
                o.Password.RequireNonAlphanumeric = false;
                o.Password.RequiredUniqueChars = 1;

                o.Lockout.AllowedForNewUsers = true;
                o.Lockout.MaxFailedAccessAttempts = 5;
                o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);

                // Guests have no email; uniqueness is a filtered unique index (see AccountConfiguration).
                o.User.RequireUniqueEmail = false;
            })
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<MemeUpDbContext>();
}
