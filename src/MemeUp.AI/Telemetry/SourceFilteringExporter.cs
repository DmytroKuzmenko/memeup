using System.Diagnostics;
using OpenTelemetry;

namespace MemeUp.AI.Telemetry;

/// <summary>
/// Passes on only the spans of the given sources. Langfuse is for LLM observability; HTTP and SQL spans
/// there would be noise and would spend its quota.
/// </summary>
public sealed class SourceFilteringExporter(BaseExporter<Activity> inner, params string[] sources) : BaseExporter<Activity>
{
    private readonly HashSet<string> _sources = new(sources, StringComparer.Ordinal);

    public override ExportResult Export(in Batch<Activity> batch)
    {
        var kept = new List<Activity>();
        foreach (var activity in batch)
        {
            if (_sources.Contains(activity.Source.Name))
            {
                kept.Add(activity);
            }
        }

        return kept.Count == 0 ? ExportResult.Success : inner.Export(new Batch<Activity>([.. kept], kept.Count));
    }

    protected override bool OnShutdown(int timeoutMilliseconds) => inner.Shutdown(timeoutMilliseconds);

    protected override bool OnForceFlush(int timeoutMilliseconds) => inner.ForceFlush(timeoutMilliseconds);

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            inner.Dispose();
        }

        base.Dispose(disposing);
    }
}
