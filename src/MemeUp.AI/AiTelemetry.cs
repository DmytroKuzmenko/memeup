namespace MemeUp.AI;

public static class AiTelemetry
{
    /// <summary>
    /// ActivitySource and Meter name for model calls. Spans follow the OpenTelemetry gen_ai semantic
    /// conventions (model, tokens, latency), which Langfuse and the Aspire dashboard understand.
    /// </summary>
    public const string SourceName = "MemeUp.AI";
}
