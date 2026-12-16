using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text;
using MemeUp.AI.Telemetry;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using OpenTelemetry;
using OpenTelemetry.Trace;

namespace MemeUp.AI.Tests;

public sealed class LangfuseTests
{
    [Fact]
    public void Options_build_the_otlp_endpoint_and_basic_auth_header()
    {
        var options = new LangfuseOptions { BaseUrl = new Uri("https://eu.langfuse.example"), PublicKey = "pk-lf-1", SecretKey = "sk-lf-2" };

        Assert.True(options.Enabled);
        Assert.Equal("https://eu.langfuse.example/api/public/otel/v1/traces", options.TracesEndpoint.ToString());
        Assert.Equal("Authorization=Basic " + Convert.ToBase64String("pk-lf-1:sk-lf-2"u8.ToArray()), options.Headers);
        Assert.False(new LangfuseOptions { PublicKey = "pk" }.Enabled);
    }

    [Fact]
    public void Only_AI_spans_pass_the_filter()
    {
        var captured = new CapturingExporter();
        using var filter = new SourceFilteringExporter(captured, AiTelemetry.SourceName);
        using var ai = new ActivitySource(AiTelemetry.SourceName);
        using var http = new ActivitySource("Microsoft.AspNetCore");
        using var listener = new ActivityListener
        {
            ShouldListenTo = _ => true,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
        };
        ActivitySource.AddActivityListener(listener);

        var spans = new[] { ai.StartActivity("ai Tutor")!, http.StartActivity("GET /api")!, ai.StartActivity("chat m")! };
        foreach (var span in spans)
        {
            span.Stop();
        }

        filter.Export(new Batch<Activity>(spans, spans.Length));

        Assert.Equal(["ai Tutor", "chat m"], captured.Exported.Select(a => a.DisplayName));
    }

    [Fact]
    public async Task AI_spans_reach_langfuse_with_basic_auth_over_otlp_http()
    {
        var received = new ConcurrentQueue<(string Path, string? Auth, int Bytes)>();
        await using var fakeLangfuse = await StartFakeLangfuseAsync(received);

        var builder = Host.CreateApplicationBuilder();
        builder.Configuration.Sources.Clear();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Langfuse:BaseUrl"] = fakeLangfuse.Urls.First(),
            ["Langfuse:PublicKey"] = "pk-lf-test",
            ["Langfuse:SecretKey"] = "sk-lf-test",
        });
        builder.Services.AddOpenTelemetry().WithTracing(_ => { });
        builder.AddLangfuseExport();

        using (var host = builder.Build())
        {
            await host.StartAsync();
            using var source = new ActivitySource(AiTelemetry.SourceName);
            using (source.StartActivity("ai Tutor"))
            {
            }

            host.Services.GetRequiredService<TracerProvider>().ForceFlush();
            await host.StopAsync();
        }

        // Parallel tests also emit MemeUp.AI spans (the source is process-wide), so there may be several exports.
        Assert.NotEmpty(received);
        Assert.All(received, request =>
        {
            Assert.Equal("/api/public/otel/v1/traces", request.Path);
            Assert.Equal("Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes("pk-lf-test:sk-lf-test")), request.Auth);
            Assert.True(request.Bytes > 0);
        });
    }

    private static async Task<WebApplication> StartFakeLangfuseAsync(ConcurrentQueue<(string, string?, int)> received)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        var app = builder.Build();
        app.MapPost("/api/public/otel/v1/traces", async (HttpRequest request) =>
        {
            using var body = new MemoryStream();
            await request.Body.CopyToAsync(body);
            received.Enqueue((request.Path, request.Headers.Authorization.ToString(), (int)body.Length));
            return Results.Ok();
        });
        await app.StartAsync();
        return app;
    }

    private sealed class CapturingExporter : BaseExporter<Activity>
    {
        public List<Activity> Exported { get; } = [];

        public override ExportResult Export(in Batch<Activity> batch)
        {
            foreach (var activity in batch)
            {
                Exported.Add(activity);
            }

            return ExportResult.Success;
        }
    }
}
