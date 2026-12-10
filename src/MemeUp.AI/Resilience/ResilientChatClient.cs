using System.Runtime.CompilerServices;
using Microsoft.Extensions.AI;
using Polly;

namespace MemeUp.AI.Resilience;

/// <summary>
/// Runs calls to one model target through its resilience pipeline.
/// Streaming is protected only until the stream opens: once tokens reach the caller, a retry would duplicate them.
/// </summary>
public sealed class ResilientChatClient(IChatClient inner, ResiliencePipeline pipeline) : DelegatingChatClient(inner)
{
    public override async Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        var history = messages as IList<ChatMessage> ?? [.. messages];
        return await pipeline.ExecuteAsync(
            async ct => await base.GetResponseAsync(history, options, ct).ConfigureAwait(false),
            cancellationToken).ConfigureAwait(false);
    }

    public override async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var history = messages as IList<ChatMessage> ?? [.. messages];

        // Retry and the circuit breaker cover opening the stream and receiving the first update. Each attempt gets
        // its own token source: the attempt timeout cancels it, but the stream must outlive the pipeline call.
        CancellationTokenSource? streamCts = null;
        var (enumerator, first) = await pipeline.ExecuteAsync(async ct =>
        {
            streamCts?.Dispose();
            streamCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            using var link = ct.Register(static s => ((CancellationTokenSource)s!).Cancel(), streamCts);
            var e = base.GetStreamingResponseAsync(history, options, streamCts.Token).GetAsyncEnumerator(streamCts.Token);
            try
            {
                return (e, await e.MoveNextAsync().ConfigureAwait(false) ? e.Current : null);
            }
            catch
            {
                await e.DisposeAsync().ConfigureAwait(false);
                throw;
            }
        }, cancellationToken).ConfigureAwait(false);

        using (streamCts)
        {
            await using (enumerator.ConfigureAwait(false))
            {
                if (first is null)
                {
                    yield break;
                }

                yield return first;
                while (await enumerator.MoveNextAsync().ConfigureAwait(false))
                {
                    yield return enumerator.Current;
                }
            }
        }
    }
}
