using System.Diagnostics;
using System.Runtime.CompilerServices;
using MemeUp.AI.Routing;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace MemeUp.AI.Budget;

/// <summary>
/// Enforces the kill switch and daily budgets before a call, and charges the call afterwards using the model
/// that actually answered (so a fallback is priced as the fallback). A refused call never reaches a provider.
/// </summary>
public sealed partial class BudgetGuardChatClient(
    IChatClient inner,
    AiFeature feature,
    IServiceScopeFactory scopes,
    IOptionsMonitor<AiBudgetOptions> budget,
    IOptionsMonitor<AiPricingOptions> pricing,
    TimeProvider clock,
    ILogger<BudgetGuardChatClient> logger) : DelegatingChatClient(inner)
{
    public override async Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        await EnsureAllowedAsync(cancellationToken).ConfigureAwait(false);
        var response = await base.GetResponseAsync(messages, options, cancellationToken).ConfigureAwait(false);
        await ChargeAsync(response.ModelId, response.Usage, cancellationToken).ConfigureAwait(false);
        return response;
    }

    public override async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        await EnsureAllowedAsync(cancellationToken).ConfigureAwait(false);

        string? model = null;
        UsageDetails? usage = null;
        await foreach (var update in base.GetStreamingResponseAsync(messages, options, cancellationToken).ConfigureAwait(false))
        {
            model ??= update.ModelId;
            foreach (var content in update.Contents.OfType<UsageContent>())
            {
                usage = content.Details;
            }

            yield return update;
        }

        await ChargeAsync(model, usage, cancellationToken).ConfigureAwait(false);
    }

    private async Task EnsureAllowedAsync(CancellationToken ct)
    {
        var limits = budget.CurrentValue;
        if (!limits.Enabled)
        {
            Refuse(AiUnavailableReason.Disabled);
        }

        var dayStart = new DateTimeOffset(clock.GetUtcNow().UtcDateTime.Date, TimeSpan.Zero);
        await using var scope = scopes.CreateAsyncScope();
        var store = scope.ServiceProvider.GetRequiredService<IAiUsageStore>();

        if (await store.SpentSinceAsync(dayStart, feature, ct).ConfigureAwait(false) >= limits.CapFor(feature)
            || (limits.DailyUsdTotal is { } total && await store.SpentSinceAsync(dayStart, null, ct).ConfigureAwait(false) >= total))
        {
            Refuse(AiUnavailableReason.BudgetExhausted);
        }
    }

    private void Refuse(AiUnavailableReason reason)
    {
        Activity.Current?.SetTag("memeup.ai.refused", reason.ToString());
        LogRefused(logger, feature, reason);
        throw new AiFeatureUnavailableException(feature, reason);
    }

    private async Task ChargeAsync(string? model, UsageDetails? usage, CancellationToken ct)
    {
        var input = usage?.InputTokenCount ?? 0;
        var output = usage?.OutputTokenCount ?? 0;
        var cost = pricing.CurrentValue.CostOf(model, input, output);
        if (cost is null)
        {
            LogUnpriced(logger, model ?? "(unknown)");
        }

        Activity.Current?.SetTag("memeup.ai.cost_usd", (double)(cost ?? 0));
        await using var scope = scopes.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IAiUsageStore>()
            .RecordAsync(new AiUsageRecord(clock.GetUtcNow(), feature, model, input, output, cost, Prompts.PromptScope.Current?.PromptVersion), ct)
            .ConfigureAwait(false);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "AI call for {Feature} refused: {Reason}")]
    private static partial void LogRefused(ILogger logger, AiFeature feature, AiUnavailableReason reason);

    [LoggerMessage(Level = LogLevel.Warning, Message = "No price configured for model {Model}; tracking tokens only (set AI:Pricing:Models)")]
    private static partial void LogUnpriced(ILogger logger, string model);
}
