using System.Security.Claims;
using System.Threading.RateLimiting;

namespace MemeUp.Api.Infrastructure;

/// <summary>
/// The per-Learner AI rate limit, for calls made inside an endpoint that is not itself AI-only (Free-Answer grading
/// inside Submit Answer). Same limits as <see cref="AiRateLimits.Learner"/>; cache hits and Choice Tasks never spend it.
/// </summary>
public sealed class AiLearnerQuota : IDisposable
{
    private readonly PartitionedRateLimiter<ClaimsPrincipal> _limiter;

    public AiLearnerQuota(IConfiguration configuration)
    {
        var perMinute = configuration.GetValue("RateLimiting:AiLearnerPerMinute", 20);
        var guestPerMinute = configuration.GetValue("RateLimiting:AiGuestPerMinute", 8);
        _limiter = PartitionedRateLimiter.Create<ClaimsPrincipal, string>(user =>
        {
            var isGuest = user.FindFirstValue("is_guest") == "true";
            var tokens = isGuest ? guestPerMinute : perMinute;
            return RateLimitPartition.GetTokenBucketLimiter($"{(isGuest ? "guest" : "learner")}:{user.FindFirstValue("sub")}", _ => new TokenBucketRateLimiterOptions
            {
                TokenLimit = tokens,
                TokensPerPeriod = tokens,
                ReplenishmentPeriod = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true,
            });
        });
    }

    public bool TryAcquire(ClaimsPrincipal user)
    {
        using var lease = _limiter.AttemptAcquire(user);
        return lease.IsAcquired;
    }

    public void Dispose() => _limiter.Dispose();
}
