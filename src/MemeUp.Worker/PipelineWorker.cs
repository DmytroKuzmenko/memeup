namespace MemeUp.Worker;

/// <summary>
/// Hosts Pipeline Runs (see CONTEXT.md). Placeholder until the Pipeline lands in week 2.
/// </summary>
public sealed partial class PipelineWorker(ILogger<PipelineWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        LogStarted(logger);
        await Task.Delay(Timeout.Infinite, stoppingToken).ConfigureAwait(false);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Pipeline worker started; waiting for Pipeline Runs")]
    private static partial void LogStarted(ILogger logger);
}
