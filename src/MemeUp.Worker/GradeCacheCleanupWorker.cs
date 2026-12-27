using MemeUp.Core.Grading;

namespace MemeUp.Worker;

/// <summary>
/// Deletes expired cached grades at start and then every hour. Runs beside the Pipeline, so a long Pipeline Run does
/// not delay it, and in the Worker, so it cannot slow down or fail the grading of an answer.
/// </summary>
public sealed partial class GradeCacheCleanupWorker(
    IServiceScopeFactory scopes, TimeProvider clock, ILogger<GradeCacheCleanupWorker> logger) : BackgroundService
{
    public static readonly TimeSpan Interval = TimeSpan.FromHours(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval, clock);
        try
        {
            do
            {
                await CleanAsync(stoppingToken).ConfigureAwait(false);
            }
            while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // The host is stopping.
        }
    }

    private async Task CleanAsync(CancellationToken ct)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var deleted = await scope.ServiceProvider.GetRequiredService<GradeCacheCleanup>().DeleteExpiredAsync(ct).ConfigureAwait(false);
            if (deleted > 0)
            {
                LogDeleted(logger, deleted);
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
#pragma warning disable CA1031 // A failed cleanup must not stop the Worker; the next one tries again.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            LogFailed(logger, ex);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Deleted {Count} expired cached grade(s)")]
    private static partial void LogDeleted(ILogger logger, int count);

    [LoggerMessage(Level = LogLevel.Error, Message = "Deleting expired cached grades failed")]
    private static partial void LogFailed(ILogger logger, Exception exception);
}
