using System.Diagnostics;
using System.Runtime.CompilerServices;
using Microsoft.Extensions.AI;

namespace MemeUp.AI.Resilience;

/// <summary>
/// Wraps every request of one feature in a span tagged with the feature, so its gen_ai spans (one per model
/// attempt, including retries and fallback) group under it in the trace and in Langfuse.
/// </summary>
public sealed class FeatureActivityChatClient(IChatClient inner, AiFeature feature) : DelegatingChatClient(inner)
{
    private static readonly ActivitySource Source = new(AiTelemetry.SourceName);

    public override async Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        using var activity = Start();
        try
        {
            return await base.GetResponseAsync(messages, options, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            activity?.SetStatus(ActivityStatusCode.Error, ex.GetType().Name);
            throw;
        }
    }

    public override async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        using var activity = Start();
        await foreach (var update in base.GetStreamingResponseAsync(messages, options, cancellationToken).ConfigureAwait(false))
        {
            yield return update;
        }
    }

    private Activity? Start()
    {
        var activity = Source.StartActivity($"ai {feature}")?.SetTag("memeup.ai.feature", feature.ToString());
        Prompts.PromptScope.Tag(activity);
        return activity;
    }
}
