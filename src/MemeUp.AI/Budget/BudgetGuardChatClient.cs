using System.Runtime.CompilerServices;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;

namespace MemeUp.AI.Budget;

/// <summary>
/// Enforces the kill switch and daily budgets before a call, and charges the call afterwards using the model
/// that actually answered (so a fallback is priced as the fallback). A refused call never reaches a provider.
/// </summary>
public sealed class BudgetGuardChatClient(
    IChatClient inner,
    AiFeature feature,
    AiBudgetGate gate,
    IOptionsMonitor<AiPricingOptions> pricing) : DelegatingChatClient(inner)
{
    public override async Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        await gate.EnsureAllowedAsync(feature, cancellationToken).ConfigureAwait(false);
        var response = await base.GetResponseAsync(messages, options, cancellationToken).ConfigureAwait(false);
        await ChargeAsync(response.ModelId, response.Usage, cancellationToken).ConfigureAwait(false);
        return response;
    }

    public override async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        await gate.EnsureAllowedAsync(feature, cancellationToken).ConfigureAwait(false);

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

    private Task ChargeAsync(string? model, UsageDetails? usage, CancellationToken ct)
    {
        var input = usage?.InputTokenCount ?? 0;
        var output = usage?.OutputTokenCount ?? 0;
        return gate.ChargeAsync(feature, model, input, output, pricing.CurrentValue.CostOf(model, input, output), ct);
    }
}
