namespace MemeUp.Api.Infrastructure;

public static class ClientIp
{
    /// <summary>
    /// The visitor's IP for rate limiting. memeup.de is proxied by Cloudflare, which sends the original address
    /// in CF-Connecting-IP; Traefik and the container network only ever show the proxy.
    /// Trade-off: a client that reaches the origin directly can set this header itself. That only lets it pick
    /// its own rate-limit bucket. Restricting the origin to Cloudflare's IP ranges at the firewall closes this.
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
