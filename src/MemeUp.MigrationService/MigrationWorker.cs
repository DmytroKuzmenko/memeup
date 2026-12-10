using System.Diagnostics;
using MemeUp.Core.Persistence;
using Microsoft.EntityFrameworkCore;

namespace MemeUp.MigrationService;

/// <summary>
/// Applies EF Core migrations, seeds development content, then exits.
/// The API waits for this resource to complete, so it never starts against an outdated schema.
/// </summary>
public sealed partial class MigrationWorker(
    IServiceProvider services,
    IConfiguration configuration,
    TimeProvider clock,
    IHostEnvironment environment,
    IHostApplicationLifetime lifetime,
    ILogger<MigrationWorker> logger) : BackgroundService
{
    public const string ActivitySourceName = "MemeUp.Migrations";
    private static readonly ActivitySource Source = new(ActivitySourceName);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var activity = Source.StartActivity("Migrate database");
        try
        {
            await using var scope = services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<MemeUpDbContext>();

            await db.Database.CreateExecutionStrategy()
                .ExecuteAsync(() => db.Database.MigrateAsync(stoppingToken)).ConfigureAwait(false);
            LogMigrated(logger);

            var curatorSeeded = await CuratorSeed.SeedAsync(scope.ServiceProvider, configuration, clock).ConfigureAwait(false);
            LogCurator(logger, curatorSeeded);

            // Demo content: always in Development; in production only until real content exists (Seed:DemoContent).
            if (environment.IsDevelopment() || configuration.GetValue("Seed:DemoContent", false))
            {
                var seeded = await DemoContentSeed.SeedAsync(db, stoppingToken).ConfigureAwait(false);
                LogSeeded(logger, seeded);
            }
        }
        catch (Exception ex)
        {
            activity?.AddException(ex);
            throw;
        }

        lifetime.StopApplication();
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Database migrations applied")]
    private static partial void LogMigrated(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Curator account configured: {Configured}")]
    private static partial void LogCurator(ILogger logger, bool configured);

    [LoggerMessage(Level = LogLevel.Information, Message = "Demo content seeded: {Seeded}")]
    private static partial void LogSeeded(ILogger logger, bool seeded);
}
