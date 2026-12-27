using System.Diagnostics;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Configurations;
using DotNet.Testcontainers.Containers;

namespace MemeUp.Api.Tests;

/// <summary>
/// deploy/compose.yml in front of a real Traefik (the server's version): only Cloudflare's addresses get through.
/// The labels are resolved by Docker Compose and handed to Traefik as a file. They are not put on a container, because
/// a Traefik that already runs on this machine would pick them up. The client address is set with the PROXY protocol,
/// which only the test's entry point accepts.
/// </summary>
public sealed class ProxyOnlyTests
{
    private const string Cloudflare4 = "173.245.48.1";
    private const string DockerGateway = "172.23.0.1";
    private static readonly string[] Paths = ["/api/info", "/media/x.png", "/"];

    [Fact]
    public async Task Only_the_proxy_reaches_the_routes()
    {
        var labels = await ComposeLabelsAsync();
        await using var traefik = await StartTraefikAsync(labels);

        var ranges = labels.Single(l => l.Key == "traefik.http.middlewares.memeup-api-proxy-only.ipallowlist.sourcerange").Value.Split(',');
        Assert.Contains(ranges, r => r.Contains(':', StringComparison.Ordinal));
        Assert.Contains(ranges, r => r.Contains('.', StringComparison.Ordinal));
        foreach (var range in ranges)
        {
            Assert.Equal(HttpStatusCode.OK, await GetAsync(traefik, IPNetwork.Parse(range).BaseAddress.ToString(), "/api/info"));
        }

        foreach (var path in Paths)
        {
            Assert.Equal(HttpStatusCode.OK, await GetAsync(traefik, Cloudflare4, path));
            Assert.Equal(HttpStatusCode.OK, await GetAsync(traefik, "2606:4700::1", path));

            // Strangers, the neighbours of a range, this host, and the gateway that direct IPv6 clients appear as.
            foreach (var outsider in new[] { "203.0.113.7", "173.245.47.255", "173.245.64.0", "127.0.0.1", DockerGateway, "2001:db8::1", "2606:4701::1", "::1" })
            {
                Assert.Equal(HttpStatusCode.Forbidden, await GetAsync(traefik, outsider, path));
            }
        }

        // Claiming a Cloudflare address in a header does not help.
        Assert.Equal(HttpStatusCode.Forbidden, await GetAsync(traefik, "203.0.113.7", "/api/info", spoof: Cloudflare4));
    }

    [Fact]
    public async Task One_setting_opens_the_routes_again()
    {
        var labels = await ComposeLabelsAsync(allowedSources: "0.0.0.0/0,::/0");
        await using var traefik = await StartTraefikAsync(labels);

        foreach (var path in Paths)
        {
            Assert.Equal(HttpStatusCode.OK, await GetAsync(traefik, "203.0.113.7", path));
            Assert.Equal(HttpStatusCode.OK, await GetAsync(traefik, "2001:db8::1", path));
        }
    }

    private static async Task<HttpStatusCode> GetAsync(IContainer traefik, string client, string path, string? spoof = null)
    {
        using var handler = new SocketsHttpHandler
        {
            SslOptions = new SslClientAuthenticationOptions
            {
#pragma warning disable CA5359 // Traefik's own throwaway certificate.
                RemoteCertificateValidationCallback = (_, _, _, _) => true,
#pragma warning restore CA5359
            },
            ConnectCallback = async (_, ct) =>
            {
                var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
                await socket.ConnectAsync(traefik.Hostname, traefik.GetMappedPublicPort(443), ct);
                var stream = new NetworkStream(socket, ownsSocket: true);
                var v6 = client.Contains(':', StringComparison.Ordinal);
                await stream.WriteAsync(Encoding.ASCII.GetBytes($"PROXY {(v6 ? "TCP6" : "TCP4")} {client} {(v6 ? "::1" : "127.0.0.1")} 50000 443\r\n"), ct);
                return stream;
            },
        };
        using var http = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(10) };
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri($"https://memeup.de{path}"));
        if (spoof is not null)
        {
            request.Headers.Add("CF-Connecting-IP", spoof);
            request.Headers.Add("X-Forwarded-For", spoof);
            request.Headers.Add("X-Real-IP", spoof);
        }

        using var response = await http.SendAsync(request);
        return response.StatusCode;
    }

    private static async Task<IContainer> StartTraefikAsync(IReadOnlyList<KeyValuePair<string, string>> labels)
    {
        var container = new ContainerBuilder("library/traefik:v3.8.3")
            .WithCommand(
                "--providers.file.filename=/etc/traefik/dynamic.yml",
                "--entrypoints.websecure.address=:443",
                "--entrypoints.websecure.proxyprotocol.insecure=true",
                "--entrypoints.backend.address=:9000",
                "--ping=true",
                "--ping.manualrouting=true")
            .WithResourceMapping(Encoding.UTF8.GetBytes(DynamicConfiguration(labels)), FilePath.Of("/etc/traefik/dynamic.yml"))
            .WithPortBinding(443, assignRandomHostPort: true)
            .WithPortBinding(9000, assignRandomHostPort: true)
            .WithWaitStrategy(Wait.ForUnixContainer().UntilHttpRequestIsSucceeded(r => r.ForPort(9000)))
            .Build();
        await container.StartAsync();
        return container;
    }

    /// <summary>Labels are the dynamic configuration with dots for nesting. The backend is Traefik's own ping, answering 200.</summary>
    private static string DynamicConfiguration(IReadOnlyList<KeyValuePair<string, string>> labels)
    {
        var root = new JsonObject();
        foreach (var (key, value) in labels.Where(l => l.Key.StartsWith("traefik.http.", StringComparison.Ordinal)))
        {
            var path = key.Split('.')[1..];
            var node = root;
            foreach (var part in path[..^1])
            {
                node = (JsonObject)(node[part] ??= new JsonObject());
            }

            node[path[^1]] = path[^1] switch
            {
                "sourcerange" or "entrypoints" or "middlewares" => new JsonArray([.. value.Split(',').Select(v => JsonValue.Create(v))]),
                "tls" => new JsonObject(),
                _ => value,
            };
        }

        var http = root["http"]!;
        foreach (var (name, router) in http["routers"]!.AsObject())
        {
            router!["service"] = name; // compose.yml names each service like its router
        }

        foreach (var (_, service) in http["services"]!.AsObject())
        {
            service!["loadbalancer"] = new JsonObject { ["servers"] = new JsonArray(new JsonObject { ["url"] = "http://127.0.0.1:9000" }) };
        }

        http["routers"]!["backend"] = new JsonObject
        {
            ["rule"] = "PathPrefix(`/`)",
            ["entrypoints"] = new JsonArray("backend"),
            ["service"] = "ping@internal",
        };
        return root.ToJsonString(); // JSON is YAML
    }

    private static async Task<IReadOnlyList<KeyValuePair<string, string>>> ComposeLabelsAsync(string allowedSources = "")
    {
        var dir = Directory.CreateTempSubdirectory("memeup-compose-");
        try
        {
            File.Copy(Path.Combine(RepoRoot(), "deploy", "compose.yml"), Path.Combine(dir.FullName, "compose.yml"));
            await File.WriteAllTextAsync(Path.Combine(dir.FullName, ".env"),
                $"MEMEUP_TAG=test\nPOSTGRES_PASSWORD=test\nJWT_SIGNING_KEY=test\nMEMEUP_ALLOWED_SOURCES={allowedSources}\n");
            using var compose = Process.Start(new ProcessStartInfo("docker", ["compose", "config", "--format", "json"])
            {
                WorkingDirectory = dir.FullName,
                RedirectStandardOutput = true,
            })!;
            var json = await compose.StandardOutput.ReadToEndAsync();
            await compose.WaitForExitAsync();
            Assert.Equal(0, compose.ExitCode);

            using var document = JsonDocument.Parse(json);
            return [.. document.RootElement.GetProperty("services").EnumerateObject()
                .Where(s => s.Value.TryGetProperty("labels", out _))
                .SelectMany(s => s.Value.GetProperty("labels").EnumerateObject())
                .Where(l => l.Name != "traefik.enable" && !l.Name.StartsWith("traefik.docker.", StringComparison.Ordinal))
                .Select(l => KeyValuePair.Create(l.Name, l.Value.GetString()!))];
        }
        finally
        {
            dir.Delete(recursive: true);
        }
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "MemeUp.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new DirectoryNotFoundException("repo root");
    }
}
