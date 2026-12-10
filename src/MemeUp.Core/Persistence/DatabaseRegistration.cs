using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using MemeUp.AI.Budget;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace MemeUp.Core.Persistence;

public static class DatabaseRegistration
{
    /// <summary>The Aspire resource name and connection string key of the application database.</summary>
    public const string ConnectionName = "memeup";

    /// <summary>
    /// Registers <see cref="MemeUpDbContext"/> with interceptors from DI, then lets Aspire add
    /// health checks, tracing, metrics and a retrying execution strategy.
    /// </summary>
    public static IHostApplicationBuilder AddMemeUpDatabase(this IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddSingleton<TimestampInterceptor>();

        builder.Services.AddDbContextPool<MemeUpDbContext>((sp, options) => options
            .UseNpgsql(builder.Configuration.GetConnectionString(ConnectionName))
            .AddInterceptors(sp.GetRequiredService<TimestampInterceptor>()));

        builder.EnrichNpgsqlDbContext<MemeUpDbContext>();

        // AI spend is stored next to everything else, so budgets survive restarts and feed AI Insights.
        builder.Services.Replace(ServiceDescriptor.Scoped<IAiUsageStore, Ai.EfAiUsageStore>());
        return builder;
    }
}
