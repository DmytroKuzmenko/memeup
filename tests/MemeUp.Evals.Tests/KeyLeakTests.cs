using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace MemeUp.Evals.Tests;

/// <summary>Runs evals/run-ci.sh, as CI does, with an invented key and a provider that repeats the key in its error.</summary>
public sealed class KeyLeakTests
{
    private const string InventedKey = "sk-invented-0123456789";
    private static readonly string[] Features = ["CardGeneration", "TaskGeneration", "Critic"];

    [Fact]
    public async Task A_key_that_the_provider_repeats_reaches_neither_the_log_nor_the_report()
    {
        var port = FreePort();
        using var provider = new HttpListener();
        provider.Prefixes.Add($"http://127.0.0.1:{port}/");
        provider.Start();
        var received = new List<string?>();
        var serving = ServeAsync(provider, received);

        var (exitCode, log, report) = await RunAsync(InventedKey, Settings(port));
        provider.Stop();
        await serving;

        Assert.Equal(1, exitCode); // a live run in which every case failed
        Assert.Contains($"Bearer {InventedKey}", received); // the key did reach the provider
        Assert.Contains("Incorrect API key provided: [redacted]", log, StringComparison.Ordinal);
        Assert.Contains("Incorrect API key provided: [redacted]", report, StringComparison.Ordinal);
        Assert.DoesNotContain(InventedKey, log, StringComparison.Ordinal);
        Assert.DoesNotContain(InventedKey, report, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("", true)] // a fork: no secrets
    [InlineData(InventedKey, false)] // a key, but no settings
    public async Task Without_keys_or_settings_the_run_is_scripted(string key, bool settings)
    {
        var (exitCode, log, report) = await RunAsync(key, settings ? Settings(1) : "");

        Assert.Equal(0, exitCode);
        Assert.Contains("Eval mode: scripted", log, StringComparison.Ordinal);
        Assert.Contains("not quality", report, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("AI__Providers__deepseek__ApiKey=" + InventedKey)]
    [InlineData(InventedKey)]
    public async Task A_key_among_the_settings_stops_the_run_without_printing_it(string line)
    {
        var (exitCode, log, _) = await RunAsync(InventedKey, line);

        Assert.Equal(1, exitCode);
        Assert.Contains("EVALS_SETTINGS line 1", log, StringComparison.Ordinal);
        Assert.DoesNotContain(InventedKey, log, StringComparison.Ordinal);
    }

    private static string Settings(int port) => string.Join('\n',
        Features
            .SelectMany(f => new[] { $"AI__Features__{f}__Provider=deepseek", $"AI__Features__{f}__Model=model-1" })
            .Concat([
                "# prices",
                $"AI__Providers__deepseek__Endpoint=http://127.0.0.1:{port}/v1",
                "AI__Pricing__Models__model-1__InputPerMillion=1",
                "AI__Pricing__Models__model-1__OutputPerMillion=1",
            ]));

    private static async Task<(int ExitCode, string Log, string Report)> RunAsync(string key, string settings)
    {
        var root = EvalTests.RepoRoot();
        var outDir = Directory.CreateTempSubdirectory("memeup-evals-");
        try
        {
            var filter = GoldenCase.Load(Path.Combine(root, "evals", "golden-set.jsonl"))[0].Id;
            var start = new ProcessStartInfo("bash", ["evals/run-ci.sh", "--out", outDir.FullName, "--filter", filter])
            {
                WorkingDirectory = root,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            start.Environment["EVALS_SETTINGS"] = settings;
            start.Environment["AI__Providers__deepseek__ApiKey"] = key;
            start.Environment["AI__Providers__openrouter__ApiKey"] = ""; // a missing secret arrives as an empty value
            start.Environment["EVALS_CONFIGURATION"] = Configuration;

            using var process = Process.Start(start)!;
            var stdout = process.StandardOutput.ReadToEndAsync();
            var stderr = process.StandardError.ReadToEndAsync();
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(60));
            await process.WaitForExitAsync(timeout.Token);
            var report = string.Concat(outDir.EnumerateFiles("eval-report.*").Select(f => File.ReadAllText(f.FullName)));
            return (process.ExitCode, await stdout + await stderr, report);
        }
        finally
        {
            outDir.Delete(recursive: true);
        }
    }

    private const string Configuration =
#if DEBUG
        "Debug";
#else
        "Release";
#endif

    private static async Task ServeAsync(HttpListener listener, List<string?> received)
    {
        while (listener.IsListening)
        {
            HttpListenerContext context;
            try
            {
                context = await listener.GetContextAsync();
            }
            catch (Exception ex) when (ex is HttpListenerException or ObjectDisposedException)
            {
                return;
            }

            var authorization = context.Request.Headers["Authorization"];
            received.Add(authorization);
            var body = Encoding.UTF8.GetBytes($$$"""{"error":{"message":"Incorrect API key provided: {{{authorization?["Bearer ".Length..]}}}","code":"invalid_api_key"}}""");
            context.Response.StatusCode = 401;
            context.Response.ContentType = "application/json";
            await context.Response.OutputStream.WriteAsync(body);
            context.Response.Close();
        }
    }

    private static int FreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }
}
