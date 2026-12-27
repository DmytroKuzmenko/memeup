using System.Globalization;
using System.Threading.RateLimiting;
using MemeUp.Api.Infrastructure;
using MemeUp.Core.Accounts;
using MemeUp.Core.Persistence;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace MemeUp.Api.Features.Auth;

public static class AuthRegistration
{
    public const string CuratorPolicy = "Curator";
    private static readonly TimeSpan ClockSkew = TimeSpan.FromSeconds(30);

    public static IServiceCollection AddAuth(this IServiceCollection services, IConfiguration configuration)
    {
        var jwt = services.AddOptions<JwtOptions>()
            .Bind(configuration.GetSection(JwtOptions.SectionName))
            .ValidateDataAnnotations();
        if (!BuildTime.IsOpenApiGeneration)
        {
            jwt.ValidateOnStart(); // production must fail fast without a signing key
        }

        services.AddMemeUpIdentityCore().AddSignInManager();
        services.AddScoped<TokenService>();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>, TimeProvider>((bearer, jwt, clock) =>
            {
                bearer.MapInboundClaims = false; // keep "sub", "role", "name" as issued
                bearer.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = jwt.Value.Issuer,
                    ValidAudience = jwt.Value.Audience,
                    IssuerSigningKey = TokenService.SigningKey(jwt.Value),
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                    NameClaimType = "name",
                    RoleClaimType = "role",
                    // Lifetime is checked against the injected clock, so tokens and the game share one notion of "now".
                    LifetimeValidator = (notBefore, expires, _, _) =>
                    {
                        var now = clock.GetUtcNow().UtcDateTime;
                        return (notBefore is null || notBefore.Value <= now + ClockSkew)
                            && (expires is null || expires.Value > now - ClockSkew);
                    },
                };
                bearer.Events = new JwtBearerEvents { OnTokenValidated = RejectDeletedAccountAsync };
            });

        services.AddAuthorizationBuilder()
            .AddPolicy(CuratorPolicy, p => p.RequireRole(Roles.Curator));

        var permitPerMinute = configuration.GetValue("RateLimiting:AuthPermitPerMinute", 10);
        var takedownsPerHour = configuration.GetValue("RateLimiting:TakedownPerHour", 5);
        services.AddRateLimiter(o =>
        {
            o.AddAiPolicies(configuration);

            o.AddPolicy(AuthEndpoints.RateLimitPolicy, http => RateLimitPartition.GetFixedWindowLimiter(
                ClientIp.For(http),
                _ => new FixedWindowRateLimiterOptions { PermitLimit = permitPerMinute, Window = TimeSpan.FromMinutes(1) }));

            o.AddPolicy(Takedown.TakedownEndpoints.RateLimitPolicy, http => RateLimitPartition.GetFixedWindowLimiter(
                ClientIp.For(http),
                _ => new FixedWindowRateLimiterOptions { PermitLimit = takedownsPerHour, Window = TimeSpan.FromHours(1) }));

            o.OnRejected = async (context, ct) =>
            {
                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                {
                    context.HttpContext.Response.Headers.RetryAfter =
                        Math.Ceiling(retryAfter.TotalSeconds).ToString(CultureInfo.InvariantCulture);
                }

                await Problems.Create(StatusCodes.Status429TooManyRequests, "rate-limited", "Too many requests", "Slow down and try again shortly.")
                    .ExecuteAsync(context.HttpContext);
            };
        });

        return services;
    }

    /// <summary>An access token outlives its Account by up to its lifetime; a deleted Account must stop working at once.</summary>
    private static async Task RejectDeletedAccountAsync(TokenValidatedContext context)
    {
        var id = context.Principal!.GetLearnerId();
        var db = context.HttpContext.RequestServices.GetRequiredService<MemeUpDbContext>();
        if (!await db.Users.AnyAsync(a => a.Id == id, context.HttpContext.RequestAborted))
        {
            context.Fail("The account no longer exists.");
        }
    }
}
