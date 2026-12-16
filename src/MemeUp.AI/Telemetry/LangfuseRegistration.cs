using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using OpenTelemetry;
using OpenTelemetry.Exporter;
using OpenTelemetry.Trace;

namespace MemeUp.AI.Telemetry;

public static class LangfuseRegistration
{
    /// <summary>
    /// Adds a second, AI-only trace exporter to Langfuse when keys are configured. The default OTLP exporter
    /// (Aspire dashboard locally) keeps receiving everything.
    /// </summary>
    public static IHostApplicationBuilder AddLangfuseExport(this IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        var options = builder.Configuration.GetSection(LangfuseOptions.SectionName).Get<LangfuseOptions>() ?? new();
        if (!options.Enabled)
        {
            return builder;
        }

        var exporter = new OtlpTraceExporter(new OtlpExporterOptions
        {
            Endpoint = options.TracesEndpoint,
            Protocol = OtlpExportProtocol.HttpProtobuf,
            Headers = options.Headers,
        });

        builder.Services.ConfigureOpenTelemetryTracerProvider(tracing => tracing
            .AddSource(AiTelemetry.SourceName)
            .AddProcessor(new BatchActivityExportProcessor(new SourceFilteringExporter(exporter, AiTelemetry.SourceName))));

        return builder;
    }
}
