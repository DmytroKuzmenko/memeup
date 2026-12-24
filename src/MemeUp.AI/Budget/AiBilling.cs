using System.ClientModel;

namespace MemeUp.AI.Budget;

internal static class AiBilling
{
    /// <summary>
    /// True when a failed call certainly cost nothing: the provider rejected the request (4xx, except a request
    /// timeout) or no connection was made. Anything else (5xx, timeout, cancellation, a broken response) may have
    /// been billed and is charged the upper estimate.
    /// </summary>
    public static bool WasNotBilled(Exception exception)
    {
        for (var e = exception; e is not null; e = e.InnerException)
        {
            if (e is ClientResultException { Status: >= 400 and < 500 and not 408 }
                or HttpRequestException
                {
                    HttpRequestError: HttpRequestError.NameResolutionError or HttpRequestError.ConnectionError
                        or HttpRequestError.SecureConnectionError,
                })
            {
                return true;
            }
        }

        return false;
    }
}
