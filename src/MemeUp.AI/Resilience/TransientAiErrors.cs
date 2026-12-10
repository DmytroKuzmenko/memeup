using System.ClientModel;
using Polly.Timeout;

namespace MemeUp.AI.Resilience;

/// <summary>Errors worth retrying on the same target. Auth, validation and not-found errors are not.</summary>
public static class TransientAiErrors
{
    private static readonly HashSet<int> RetryableStatus = [408, 409, 429, 500, 502, 503, 504];

    public static bool IsTransient(Exception exception) => exception switch
    {
        TimeoutRejectedException => true,
        HttpRequestException => true,
        IOException => true,
        ClientResultException { Status: 0 } => true, // connection-level failure, no HTTP response
        ClientResultException e => RetryableStatus.Contains(e.Status),
        _ => false,
    };
}
