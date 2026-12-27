namespace MemeUp.Api.Infrastructure;

public static class ClientIp
{
    /// <summary>
    /// The visitor's IP for rate limiting. memeup.de is proxied by Cloudflare, which sends the original address
    /// in CF-Connecting-IP; Traefik and the container network only ever show the proxy.
    /// The header can be trusted only because Traefik refuses every request that does not come from Cloudflare
    /// (the proxy-only middlewares in deploy/compose.yml). Without them a client could pick its own rate-limit bucket.
    /// </summary>
    public static string For(HttpContext http)
    {
        ArgumentNullException.ThrowIfNull(http);
        var forwarded = http.Request.Headers["CF-Connecting-IP"].ToString();
        return !string.IsNullOrWhiteSpace(forwarded)
            ? forwarded
            : http.Connection.RemoteIpAddress?.ToString() ?? "unknown";
    }
}
