using MemeUp.AI.Routing;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace MemeUp.Api.Infrastructure;

/// <summary>
/// Turns "AI unavailable" (not configured, switched off, budget spent) into a 503 problem the UI can explain,
/// instead of a generic 500. The reason is exposed so the client can say "back tomorrow" vs "try later".
/// </summary>
public sealed class AiUnavailableExceptionHandler(IProblemDetailsService problems) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(httpContext);
        if (exception is not AiFeatureUnavailableException unavailable)
        {
            return false;
        }

        httpContext.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
        if (unavailable.Reason == AiUnavailableReason.BudgetExhausted)
        {
            httpContext.Response.Headers.RetryAfter = "3600";
        }

        return await problems.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = new ProblemDetails
            {
                Status = StatusCodes.Status503ServiceUnavailable,
                Type = Problems.TypePrefix + "ai-unavailable",
                Title = "AI is taking a break",
                Detail = "This AI feature is unavailable right now. Everything else keeps working.",
                Extensions = { ["reason"] = unavailable.Reason.ToString(), ["feature"] = unavailable.Feature?.ToString() },
            },
        });
    }
}
