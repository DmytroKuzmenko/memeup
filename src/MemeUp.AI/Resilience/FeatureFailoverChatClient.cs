using System.Diagnostics;
using System.Runtime.CompilerServices;
using Microsoft.Extensions.AI;

namespace MemeUp.AI.Resilience;

/// <summary>
/// Tries the feature's targets in order: primary, then fallback (ADR-0005). A target fails over only when it
/// throws before producing output; caller cancellation and a budget refusal are never treated as failures. Each switch is recorded
/// on the current span, so a trace shows when and why the fallback model answered.
/// </summary>
/// <remarks>
/// Microsoft.Extensions.AI ships an OrderedFailoverChatClient, but it is sealed and still experimental (MEAI001);
/// this path is too central to depend on an API that may change.
/// </remarks>
public sealed class FeatureFailoverChatClient : IChatClient
{
    private readonly IReadOnlyList<IChatClient> _targets;

    public FeatureFailoverChatClient(IReadOnlyList<IChatClient> targets)
    {
        ArgumentNullException.ThrowIfNull(targets);
        ArgumentOutOfRangeException.ThrowIfZero(targets.Count);
        _targets = targets;
    }

    public async Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        var history = messages as IList<ChatMessage> ?? [.. messages];
        for (var i = 0; ; i++)
        {
            try
            {
                return await _targets[i].GetResponseAsync(history, options, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (CanFailOver(ex, i, cancellationToken))
            {
                RecordFailover(_targets[i], ex);
            }
        }
    }

    public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var history = messages as IList<ChatMessage> ?? [.. messages];
        for (var i = 0; ; i++)
        {
            var stream = _targets[i].GetStreamingResponseAsync(history, options, cancellationToken).GetAsyncEnumerator(cancellationToken);
            ChatResponseUpdate? first;
            try
            {
                first = await stream.MoveNextAsync().ConfigureAwait(false) ? stream.Current : null;
            }
            catch (Exception ex) when (CanFailOver(ex, i, cancellationToken))
            {
                await stream.DisposeAsync().ConfigureAwait(false);
                RecordFailover(_targets[i], ex);
                continue;
            }

            // Output has started: from here on, errors surface to the caller instead of switching models.
            await using (stream.ConfigureAwait(false))
            {
                if (first is null)
                {
                    yield break;
                }

                yield return first;
                while (await stream.MoveNextAsync().ConfigureAwait(false))
                {
                    yield return stream.Current;
                }
            }

            yield break;
        }
    }

    public object? GetService(Type serviceType, object? serviceKey = null) =>
        serviceType.IsInstanceOfType(this) ? this : _targets[0].GetService(serviceType, serviceKey);

    public void Dispose()
    {
        foreach (var target in _targets)
        {
            target.Dispose();
        }
    }

    private bool CanFailOver(Exception ex, int index, CancellationToken cancellationToken) =>
        index < _targets.Count - 1 && ex is not Routing.AiFeatureUnavailableException
        && !(ex is OperationCanceledException && cancellationToken.IsCancellationRequested);

    private static void RecordFailover(IChatClient failed, Exception error)
    {
        var activity = Activity.Current;
        activity?.AddEvent(new ActivityEvent("memeup.ai.failover", tags: new ActivityTagsCollection
        {
            ["memeup.ai.failed_model"] = failed.GetService<ChatClientMetadata>()?.DefaultModelId,
            ["error.type"] = error.GetType().Name,
        }));
        activity?.SetTag("memeup.ai.fallback_used", true);
    }
}
