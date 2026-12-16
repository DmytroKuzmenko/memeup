using System.Net;
using System.Net.Sockets;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace MemeUp.Core.Storage;

public sealed class ImageFetchOptions
{
    public const string SectionName = "ImageFetch";

    public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(15);

    public int MaxRedirects { get; set; } = 3;

    /// <summary>Only for tests and local development. Never enable in production.</summary>
    public bool AllowPrivateNetworks { get; set; }
}

public sealed class ImageFetchException(string message) : Exception(message)
{
    public ImageFetchException()
        : this("Image could not be fetched.")
    {
    }

    public ImageFetchException(string message, Exception innerException)
        : this($"{message} {innerException?.Message}")
    {
    }
}

/// <summary>
/// Downloads an image from a URL a Curator (or later the Candidate ingestion) supplied, without becoming an SSRF
/// proxy into the server's network. The check runs in <see cref="SocketsHttpHandler.ConnectCallback"/> against the
/// address actually being connected to, so DNS rebinding and redirects to internal hosts are refused too.
/// </summary>
public sealed class SafeImageFetcher(IHttpClientFactory http, IMediaStorage storage)
{
    public const string HttpClientName = "MemeUp.ImageFetch";

    public async Task<StoredMedia> FetchAsync(Uri url, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(url);
        if (url.Scheme != Uri.UriSchemeHttps && url.Scheme != Uri.UriSchemeHttp)
        {
            throw new ImageFetchException("Only http and https URLs can be fetched.");
        }

        using var response = await SendAsync(url, ct).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            throw new ImageFetchException($"The source answered {(int)response.StatusCode}.");
        }

        await using var body = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        var result = await storage.SaveImageAsync(body, ct).ConfigureAwait(false);
        return result.Media ?? throw new ImageFetchException(result.Rejection switch
        {
            MediaRejection.TooLarge => "The image is too large.",
            MediaRejection.UnsupportedFormat => "The URL does not point to a PNG, JPEG, WebP or GIF image.",
            _ => "The image is empty.",
        });
    }

    private async Task<HttpResponseMessage> SendAsync(Uri url, CancellationToken ct)
    {
        try
        {
            return await http.CreateClient(HttpClientName).GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
        }
        catch (HttpRequestException ex) when (FindBlocked(ex) is { } blocked)
        {
            throw blocked;
        }
        catch (HttpRequestException ex)
        {
            throw new ImageFetchException($"The source could not be reached ({ex.HttpRequestError}).");
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new ImageFetchException("The source took too long to answer.");
        }
    }

    private static ImageFetchException? FindBlocked(Exception? ex)
    {
        for (; ex is not null; ex = ex.InnerException)
        {
            if (ex is ImageFetchException blocked)
            {
                return blocked;
            }
        }

        return null;
    }

    public static void Register(IServiceCollection services)
    {
        services.AddSingleton<SafeImageFetcher>();
#pragma warning disable EXTEXP0001 // RemoveAllResilienceHandlers: experimental, but the documented way to opt one client out
        services.AddHttpClient(HttpClientName, (sp, client) =>
            {
                client.Timeout = sp.GetRequiredService<IOptions<ImageFetchOptions>>().Value.Timeout;
                client.DefaultRequestHeaders.UserAgent.ParseAdd("MemeUpBot/1.0 (+https://memeup.de)");
            })
            // One attempt with its own timeout: a refused address must not be retried, and a slow source is
            // the source's problem. (ServiceDefaults would otherwise add retries to every client.)
            .RemoveAllResilienceHandlers()
            .ConfigurePrimaryHttpMessageHandler(sp =>
            {
                var options = sp.GetRequiredService<IOptions<ImageFetchOptions>>().Value;
                return new SocketsHttpHandler
                {
                    AllowAutoRedirect = true,
                    MaxAutomaticRedirections = options.MaxRedirects,
                    ConnectCallback = (context, token) => ConnectToPublicAddressAsync(context, options.AllowPrivateNetworks, token),
                };
            });
#pragma warning restore EXTEXP0001
    }

    private static async ValueTask<Stream> ConnectToPublicAddressAsync(
        SocketsHttpConnectionContext context, bool allowPrivate, CancellationToken ct)
    {
        var addresses = await Dns.GetHostAddressesAsync(context.DnsEndPoint.Host, ct).ConfigureAwait(false);
        var address = addresses.FirstOrDefault(a => allowPrivate || NetworkRules.IsPublic(a))
            ?? throw new ImageFetchException($"'{context.DnsEndPoint.Host}' does not resolve to a public address.");

        var socket = new Socket(address.AddressFamily, SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
        try
        {
            await socket.ConnectAsync(new IPEndPoint(address, context.DnsEndPoint.Port), ct).ConfigureAwait(false);
            return new NetworkStream(socket, ownsSocket: true);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }
}

/// <summary>Which addresses count as "the public internet".</summary>
public static class NetworkRules
{
    public static bool IsPublic(IPAddress address)
    {
        ArgumentNullException.ThrowIfNull(address);
        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        if (IPAddress.IsLoopback(address) || address.Equals(IPAddress.Any) || address.Equals(IPAddress.IPv6Any)
            || address.Equals(IPAddress.Broadcast) || address.Equals(IPAddress.IPv6None))
        {
            return false;
        }

        if (address.AddressFamily == AddressFamily.InterNetwork)
        {
            var b = address.GetAddressBytes();
            return !(b[0] == 0                                   // "this" network
                || b[0] == 10                                    // private
                || (b[0] == 100 && b[1] is >= 64 and <= 127)     // carrier-grade NAT
                || (b[0] == 169 && b[1] == 254)                  // link-local, incl. cloud metadata 169.254.169.254
                || (b[0] == 172 && b[1] is >= 16 and <= 31)      // private
                || (b[0] == 192 && b[1] == 168)                  // private
                || (b[0] == 192 && b[1] == 0 && b[2] == 0)       // IETF protocol assignments
                || (b[0] == 198 && b[1] is 18 or 19)             // benchmarking
                || b[0] >= 224);                                 // multicast and reserved
        }

        return !(address.IsIPv6LinkLocal || address.IsIPv6SiteLocal || address.IsIPv6Multicast
            || address.IsIPv6UniqueLocal                         // fc00::/7
            || address.GetAddressBytes() is [0x20, 0x01, 0x0d, 0xb8, ..]); // documentation 2001:db8::/32
    }
}
