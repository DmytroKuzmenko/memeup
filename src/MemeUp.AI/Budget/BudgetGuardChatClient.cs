using System.Runtime.CompilerServices;
using System.Text;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;

namespace MemeUp.AI.Budget;

/// <summary>
/// Guards the calls to one model target, so every retry and the fallback are checked and charged on their own.
/// Before a call: kill switch, price, daily budgets, and a reservation of its upper cost estimate. After it: the
/// reported usage, or the estimate when the call was cancelled, failed after sending or reported no usage.
/// A refused call never reaches the provider.
/// </summary>
public sealed class BudgetGuardChatClient(
    IChatClient inner,
    AiFeature feature,
    string model,
    AiBudgetGate gate,
    IOptionsMonitor<AiPricingOptions> pricing) : DelegatingChatClient(inner)
{
    // Upper allowances for what cannot be counted from the text: message framing and one attached image.
    private const int TokensPerMessage = 16;
    private const int TokensPerAttachment = 4096;

    public override async Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        var history = messages as IList<ChatMessage> ?? [.. messages];
        var limited = Limit(options);
        var target = limited.ModelId ?? model;
        await using var reservation = await ReserveAsync(target, history, limited, cancellationToken).ConfigureAwait(false);

        ChatResponse response;
        try
        {
            response = await base.GetResponseAsync(history, limited, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (!AiBilling.WasNotBilled(ex))
        {
            await gate.ChargeAsync(feature, target, 0, 0, reservation.Amount).ConfigureAwait(false);
            throw;
        }

        await ChargeAsync(target, response.ModelId, response.Usage, reservation).ConfigureAwait(false);
        return response;
    }

    public override async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var history = messages as IList<ChatMessage> ?? [.. messages];
        var limited = Limit(options);
        var target = limited.ModelId ?? model;
        await using var reservation = await ReserveAsync(target, history, limited, cancellationToken).ConfigureAwait(false);

        string? answering = null;
        UsageDetails? usage = null;
        var billed = true;
        try
        {
            await using var updates = base.GetStreamingResponseAsync(history, limited, cancellationToken)
                .GetAsyncEnumerator(cancellationToken);
            while (true)
            {
                try
                {
                    if (!await updates.MoveNextAsync().ConfigureAwait(false))
                    {
                        break;
                    }
                }
                catch (Exception ex) when (AiBilling.WasNotBilled(ex))
                {
                    billed = false;
                    throw;
                }

                var update = updates.Current;
                answering ??= update.ModelId;
                foreach (var content in update.Contents.OfType<UsageContent>())
                {
                    usage = content.Details;
                }

                yield return update;
            }
        }
        finally // also when the stream fails or the caller stops reading
        {
            if (billed)
            {
                await ChargeAsync(target, answering, usage, reservation).ConfigureAwait(false);
            }
        }
    }

    private ChatOptions Limit(ChatOptions? options)
    {
        var limited = options?.Clone() ?? new ChatOptions();
        limited.MaxOutputTokens ??= gate.MaxOutputTokens;
        return limited;
    }

    private Task<AiBudgetReservation> ReserveAsync(string target, IList<ChatMessage> messages, ChatOptions options, CancellationToken ct) =>
        gate.ReserveAsync(feature, target, pricing.CurrentValue.CostOf(target, InputBound(messages, options), options.MaxOutputTokens!.Value), ct);

    /// <summary>A token is at least one byte, so the UTF-8 length bounds the token count of any text.</summary>
    private static long InputBound(IList<ChatMessage> messages, ChatOptions options)
    {
        long tokens = Bytes(options.Instructions) + Bytes((options.ResponseFormat as ChatResponseFormatJson)?.Schema?.GetRawText());
        foreach (var message in messages)
        {
            tokens += TokensPerMessage;
            foreach (var content in message.Contents)
            {
                tokens += content is TextContent text ? Bytes(text.Text) : TokensPerAttachment;
            }
        }

        return tokens;
    }

    private static int Bytes(string? text) => text is null ? 0 : Encoding.UTF8.GetByteCount(text);

    private Task ChargeAsync(string target, string? answering, UsageDetails? usage, AiBudgetReservation reservation)
    {
        var input = usage?.InputTokenCount;
        var output = usage?.OutputTokenCount;

        // Providers often answer under a dated name: the configured model's price applies then.
        var cost = input is null || output is null
            ? null
            : pricing.CurrentValue.CostOf(answering, input.Value, output.Value) ?? pricing.CurrentValue.CostOf(target, input.Value, output.Value);
        return gate.ChargeAsync(feature, answering ?? target, input ?? 0, output ?? 0, cost ?? reservation.Amount);
    }
}
