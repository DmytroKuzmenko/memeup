using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace MemeUp.Api.Infrastructure;

/// <summary>
/// Rate limits for endpoints that call models (Tutor, Free-Answer grading, Sandbox). They sit in front of the
/// budget: the budget caps spend per day, these stop one client from spending it alone.
/// </summary>
public static class AiRateLimits
{
    /// <summary>Signed-in Learners, per account; Guests get a smaller bucket.</summary>
    public const string Learner = "ai-learner";

    /// <summary>The public Sandbox, per client IP (no account needed).</summary>
    public const string Sandbox = "ai-sandbox";

    public static RateLimiterOptions AddAiPolicies(this RateLimiterOptions options, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(options);
        var perMinute = configuration.GetValue("RateLimiting:AiLearnerPerMinute", 20);
        var guestPerMinute = configuration.GetValue("RateLimiting:AiGuestPerMinute", 8);
        var sandboxPerHour = configuration.GetValue("RateLimiting:AiSandboxPerHour", 5);

        options.AddPolicy(Learner, http =>
        {
            var account = http.User.FindFirstValue("sub") ?? ClientIp.For(http);
            var isGuest = http.User.FindFirstValue("is_guest") == "true";
            return RateLimitPartition.GetTokenBucketLimiter($"{(isGuest ? "guest" : "learner")}:{account}", _ => Bucket(isGuest ? guestPerMinute : perMinute, TimeSpan.FromMinutes(1)));
        });

        options.AddPolicy(Sandbox, http =>
            RateLimitPartition.GetTokenBucketLimiter(ClientIp.For(http), _ => Bucket(sandboxPerHour, TimeSpan.FromHours(1))));

        return options;
    }

    private static TokenBucketRateLimiterOptions Bucket(int tokens, TimeSpan period) => new()
    {
        TokenLimit = tokens,
        TokensPerPeriod = tokens,
        ReplenishmentPeriod = period,
        QueueLimit = 0,
        AutoReplenishment = true,
    };
}
