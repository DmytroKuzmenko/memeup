using System.Diagnostics;
using MemeUp.AI.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace MemeUp.AI.Budget;

/// <summary>
/// The kill switch, prices and daily budgets, shared by every kind of model call (chat and images): a call's
/// upper cost estimate is reserved before it and replaced by its charge after it. A refused call never reaches
/// a provider.
/// </summary>
public sealed partial class AiBudgetGate(
    IServiceScopeFactory scopes,
    IOptionsMonitor<AiBudgetOptions> budget,
    TimeProvider clock,
    ILogger<AiBudgetGate> logger) : IDisposable
{
    private readonly SemaphoreSlim _sync = new(1, 1);
    private readonly Dictionary<AiFeature, decimal> _reserved = []; // calls in flight in this process

    /// <summary>Output token limit for chat calls that set none, so that their cost has an upper bound.</summary>
    public int MaxOutputTokens => budget.CurrentValue.MaxOutputTokens;

    /// <summary>
    /// Reserves <paramref name="estimate"/> until the result is disposed; charge the call before that. A call is
    /// admitted while its caps are not reached, and next to other calls in flight only if its estimate still fits,
    /// so parallel calls cannot together pass a cap.
    /// </summary>
    /// <param name="estimate">Upper cost estimate, or null when the model has no price.</param>
    /// <exception cref="AiFeatureUnavailableException">
    /// The kill switch is off, the model has no price or a daily budget is spent.
    /// </exception>
    public async Task<AiBudgetReservation> ReserveAsync(AiFeature feature, string model, decimal? estimate, CancellationToken ct)
    {
        var limits = budget.CurrentValue;
        if (!limits.Enabled)
        {
            Refuse(feature, AiUnavailableReason.Disabled);
        }

        if (estimate is not { } amount)
        {
            LogUnpriced(logger, feature, model);
            Refuse(feature, AiUnavailableReason.NotConfigured);
            return null!; // unreachable: Refuse throws
        }

        var dayStart = new DateTimeOffset(clock.GetUtcNow().UtcDateTime.Date, TimeSpan.Zero);
        await using var scope = scopes.CreateAsyncScope();
        var store = scope.ServiceProvider.GetRequiredService<IAiUsageStore>();

        await _sync.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            var reserved = _reserved.GetValueOrDefault(feature);
            if (IsOver(await store.SpentSinceAsync(dayStart, feature, ct).ConfigureAwait(false), reserved, amount, limits.CapFor(feature))
                || (limits.DailyUsdTotal is { } total
                    && IsOver(await store.SpentSinceAsync(dayStart, null, ct).ConfigureAwait(false), _reserved.Values.Sum(), amount, total)))
            {
                Refuse(feature, AiUnavailableReason.BudgetExhausted);
            }

            _reserved[feature] = reserved + amount;
            return new AiBudgetReservation(this, feature, amount);
        }
        finally
        {
            _sync.Release();
        }
    }

    public void Dispose() => _sync.Dispose();

    internal async ValueTask ReleaseAsync(AiFeature feature, decimal amount)
    {
        await _sync.WaitAsync().ConfigureAwait(false);
        try
        {
            _reserved[feature] -= amount;
        }
        finally
        {
            _sync.Release();
        }
    }

    // A call with nothing else in flight may cross the cap with its own cost; it must not be locked out by a high estimate.
    private static bool IsOver(decimal spent, decimal reserved, decimal estimate, decimal cap) =>
        spent + reserved >= cap || (reserved > 0 && spent + reserved + estimate > cap);

    /// <summary>Records a call. Not cancellable: a call that was sent is charged even if the caller has gone.</summary>
    public async Task ChargeAsync(AiFeature feature, string? model, long inputTokens, long outputTokens, decimal cost)
    {
        // Retries and failover make several calls under one feature span, so the tag adds them up.
        var spanCost = Activity.Current?.GetTagItem("memeup.ai.cost_usd") as double? ?? 0;
        Activity.Current?.SetTag("memeup.ai.cost_usd", spanCost + (double)cost);
        await using var scope = scopes.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IAiUsageStore>()
            .RecordAsync(new AiUsageRecord(clock.GetUtcNow(), feature, model, inputTokens, outputTokens, cost, Prompts.PromptScope.Current?.PromptVersion), CancellationToken.None)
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

    [LoggerMessage(Level = LogLevel.Warning, Message = "AI call for {Feature} refused: no price for model {Model} (set it under AI:Pricing:Models)")]
    private static partial void LogUnpriced(ILogger logger, AiFeature feature, string model);
}
