using Microsoft.Extensions.AI;

namespace MemeUp.AI.Routing;

/// <summary>
/// Stands in for an unconfigured feature, so the app starts without API keys (local dev, tests, CI)
/// and fails only when the feature is actually used, with a message that says what to configure.
/// </summary>
internal sealed class UnavailableChatClient(AiFeature feature) : IChatClient
{
    public Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
        throw new AiFeatureUnavailableException(feature);

    public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
        throw new AiFeatureUnavailableException(feature);

    public object? GetService(Type serviceType, object? serviceKey = null) =>
        serviceType == typeof(AiFeature) ? feature : null;

    public void Dispose()
    {
    }
}
