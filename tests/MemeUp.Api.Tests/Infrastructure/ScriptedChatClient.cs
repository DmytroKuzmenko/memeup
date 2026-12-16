using System.Collections.Concurrent;
using Microsoft.Extensions.AI;

namespace MemeUp.Api.Tests.Infrastructure;

/// <summary>A model stand-in for integration tests: answers with whatever the test scripts and records each call.</summary>
public sealed class ScriptedChatClient(Func<IList<ChatMessage>, string> defaultReply) : IChatClient
{
    private readonly Func<IList<ChatMessage>, string> _defaultReply = defaultReply;

    public Func<IList<ChatMessage>, string> Reply { get; set; } = defaultReply;

    /// <summary>When set, every call throws it (e.g. AI unavailable).</summary>
    public Exception? Failure { get; set; }

    public ConcurrentQueue<IList<ChatMessage>> Calls { get; } = new();

    public void Reset(Func<IList<ChatMessage>, string>? reply = null)
    {
        Reply = reply ?? _defaultReply;
        Failure = null;
        Calls.Clear();
    }

    public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        var history = messages.ToList();
        Calls.Enqueue(history);
        if (Failure is not null)
        {
            throw Failure;
        }

        return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, Reply(history))) { ModelId = "scripted" });
    }

    public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public object? GetService(Type serviceType, object? serviceKey = null) => null;

    public void Dispose()
    {
    }
}
