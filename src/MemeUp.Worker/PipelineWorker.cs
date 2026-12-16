using MemeUp.Core.Memes.Pipeline;

namespace MemeUp.Worker;

/// <summary>
/// Runs the Pipeline: claims queued Pipeline Runs one at a time and executes them. Polls every few seconds when
/// idle; periodically puts runs abandoned by a crashed worker back into the queue.
/// </summary>
public sealed partial class PipelineWorker(IServiceScopeFactory scopes, ILogger<PipelineWorker> logger) : BackgroundService
{
    private static readonly TimeSpan IdleDelay = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan RecoveryInterval = TimeSpan.FromMinutes(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        LogStarted(logger);
        var nextRecovery = DateTimeOffset.MinValue;

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var dispatcher = scope.ServiceProvider.GetRequiredService<PipelineDispatcher>();

                if (DateTimeOffset.UtcNow >= nextRecovery)
                {
                    var recovered = await dispatcher.RecoverStaleAsync(stoppingToken).ConfigureAwait(false);
                    if (recovered > 0)
                    {
                        LogRecovered(logger, recovered);
                    }

                    nextRecovery = DateTimeOffset.UtcNow + RecoveryInterval;
                }

                var run = await dispatcher.ClaimNextAsync(stoppingToken).ConfigureAwait(false);
                if (run is null)
                {
                    await Task.Delay(IdleDelay, stoppingToken).ConfigureAwait(false);
                    continue;
                }

                LogRunStarted(logger, run.Id, run.MemeId);
                await scope.ServiceProvider.GetRequiredService<MemePipeline>().RunAsync(run, stoppingToken).ConfigureAwait(false);
                LogRunFinished(logger, run.Id, run.Status, run.Error);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
#pragma warning disable CA1031 // The worker must survive any single failure; the run itself stays claimable via recovery.
            catch (Exception ex)
#pragma warning restore CA1031
            {
                LogLoopFailed(logger, ex);
                await Task.Delay(IdleDelay, stoppingToken).ConfigureAwait(false);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Pipeline worker started")]
    private static partial void LogStarted(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Pipeline Run {RunId} started for Meme {MemeId}")]
    private static partial void LogRunStarted(ILogger logger, Guid runId, Guid memeId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Pipeline Run {RunId} finished: {Status} {Error}")]
    private static partial void LogRunFinished(ILogger logger, Guid runId, MemeUp.Core.Memes.PipelineRunStatus status, string? error);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Recovered {Count} abandoned Pipeline Run(s)")]
    private static partial void LogRecovered(ILogger logger, int count);

    [LoggerMessage(Level = LogLevel.Error, Message = "Pipeline worker loop failed")]
    private static partial void LogLoopFailed(ILogger logger, Exception exception);
}
