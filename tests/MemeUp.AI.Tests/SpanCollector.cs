using System.Collections.Concurrent;
using System.Diagnostics;

namespace MemeUp.AI.Tests;

/// <summary>
/// Collects MemeUp.AI spans of one test only. Listeners are process-wide and tests run in parallel, so spans are
/// filtered to the trace of a root activity started by this collector.
/// </summary>
public sealed class SpanCollector : IDisposable
{
    private static readonly ActivitySource TestSource = new("MemeUp.AI.Tests");
    private readonly ConcurrentQueue<Activity> _spans = new();
    private readonly ActivityListener _listener;
    private readonly Activity _root;

    public SpanCollector()
    {
        _listener = new ActivityListener
        {
            ShouldListenTo = s => s.Name is AiTelemetry.SourceName or "MemeUp.AI.Tests",
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = a =>
            {
                if (a.TraceId == _root?.TraceId && a.Source.Name == AiTelemetry.SourceName)
                {
                    _spans.Enqueue(a);
                }
            },
        };
        ActivitySource.AddActivityListener(_listener);
        _root = TestSource.StartActivity("test")!;
    }

    public IReadOnlyList<Activity> Spans => [.. _spans];

    public void Dispose()
    {
        _root.Dispose();
        _listener.Dispose();
    }
}
