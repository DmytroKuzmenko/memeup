using System.Diagnostics;
using MemeUp.AI.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace MemeUp.AI.Budget;

/// <summary>
/// The kill switch and daily budgets, shared by every kind of model call (chat and images): checked before a
/// call, charged after it. A refused call never reaches a provider.
/// </summary>
public sealed partial class AiBudgetGate(
    IServiceScopeFactory scopes,
    IOptionsMonitor<AiBudgetOptions> budget,
    TimeProvider clock,
    ILogger<AiBudgetGate> logger)
{
    /// <exception cref="AiFeatureUnavailableException">The kill switch is off or a daily budget is spent.</exception>
    public async Task EnsureAllowedAsync(AiFeature feature, CancellationToken ct)
    {
        var limits = budget.CurrentValue;
        if (!limits.Enabled)
        {
            Refuse(feature, AiUnavailableReason.Disabled);
        }

        var dayStart = new DateTimeOffset(clock.GetUtcNow().UtcDateTime.Date, TimeSpan.Zero);
        await using var scope = scopes.CreateAsyncScope();
        var store = scope.ServiceProvider.GetRequiredService<IAiUsageStore>();

        if (await store.SpentSinceAsync(dayStart, feature, ct).ConfigureAwait(false) >= limits.CapFor(feature)
            || (limits.DailyUsdTotal is { } total && await store.SpentSinceAsync(dayStart, null, ct).ConfigureAwait(false) >= total))
        {
            Refuse(feature, AiUnavailableReason.BudgetExhausted);
        }
    }

    public async Task ChargeAsync(AiFeature feature, string? model, long inputTokens, long outputTokens, decimal? cost, CancellationToken ct)
    {
        if (cost is null)
        {
            LogUnpriced(logger, model ?? "(unknown)");
        }

        Activity.Current?.SetTag("memeup.ai.cost_usd", (double)(cost ?? 0));
        await using var scope = scopes.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IAiUsageStore>()
            .RecordAsync(new AiUsageRecord(clock.GetUtcNow(), feature, model, inputTokens, outputTokens, cost, Prompts.PromptScope.Current?.PromptVersion), ct)
            .ConfigureAwait(false);
    }

    private void Refuse(AiFeature feature, AiUnavailableReason reason)
    {
        Activity.Current?.SetTag("memeup.ai.refused", reason.ToString());
        LogRefused(logger, feature, reason);
        throw new AiFeatureUnavailableException(feature, reason);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "AI call for {Feature} refused: {Reason}")]
    private static partial void LogRefused(ILogger logger, AiFeature feature, AiUnavailableReason reason);

    [LoggerMessage(Level = LogLevel.Warning, Message = "No price configured for model {Model}; tracking usage without cost (set AI:Pricing:Models)")]
    private static partial void LogUnpriced(ILogger logger, string model);
}
