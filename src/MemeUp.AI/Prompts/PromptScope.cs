using System.Diagnostics;
using Microsoft.Extensions.AI;

namespace MemeUp.AI.Prompts;

/// <summary>
/// Carries the prompt version of the current call through the client pipeline (async-local), so the feature span
/// and the usage record can name it without sending anything extra to the provider.
/// </summary>
public static class PromptScope
{
    private static readonly AsyncLocal<PromptTemplate?> CurrentTemplate = new();

    public static PromptTemplate? Current => CurrentTemplate.Value;

    /// <summary>Sends a rendered prompt and records which prompt version produced the answer.</summary>
    public static async Task<ChatResponse> GetResponseAsync(
        this IChatClient client, RenderedPrompt prompt, ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(prompt);

        return await RunAsync(prompt.Template, () => client.GetResponseAsync(prompt.Messages, options, cancellationToken)).ConfigureAwait(false);
    }

    /// <summary>Runs <paramref name="call"/> with <paramref name="template"/> as the current prompt.</summary>
    public static async Task<TResult> RunAsync<TResult>(PromptTemplate template, Func<Task<TResult>> call)
    {
        ArgumentNullException.ThrowIfNull(call);
        var previous = CurrentTemplate.Value;
        CurrentTemplate.Value = template;
        try
        {
            return await call().ConfigureAwait(false);
        }
        finally
        {
            CurrentTemplate.Value = previous;
        }
    }

    internal static void Tag(Activity? activity)
    {
        if (activity is not null && Current is { } template)
        {
            activity.SetTag("memeup.prompt.id", template.Id);
            activity.SetTag("memeup.prompt.version", template.PromptVersion);
        }
    }
}
