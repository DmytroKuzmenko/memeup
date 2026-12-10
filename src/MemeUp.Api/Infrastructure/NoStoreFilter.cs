namespace MemeUp.Api.Infrastructure;

/// <summary>Per-Learner game state must never be cached by browsers or proxies.</summary>
public sealed class NoStoreFilter : IEndpointFilter
{
    public ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);

        var headers = context.HttpContext.Response.Headers;
        headers.CacheControl = "no-store";
        headers.Vary = "Authorization";
        return next(context);
    }
}
