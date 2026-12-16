using System.ComponentModel.DataAnnotations;
using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using MemeUp.AI.Prompts;
using MemeUp.AI.Routing;
using Microsoft.Extensions.AI;

namespace MemeUp.AI.Structured;

/// <summary>Domain checks a parsed result can run on itself, beyond what the JSON schema can express.</summary>
public interface ISelfValidating
{
    IEnumerable<string> Validate();
}

/// <summary>A parsed, validated result and how many repair rounds it took.</summary>
public sealed record StructuredResult<T>(T Value, int RepairRounds, ChatResponse Response);

/// <summary>Raised when the model still returns invalid output after all repair rounds.</summary>
public sealed class StructuredOutputException : Exception
{
    public StructuredOutputException(string message, IReadOnlyList<string> errors, string? lastOutput)
        : base(message)
    {
        Errors = errors;
        LastOutput = lastOutput;
    }

    public StructuredOutputException()
    {
    }

    public StructuredOutputException(string message)
        : base(message)
    {
    }

    public StructuredOutputException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    public IReadOnlyList<string> Errors { get; } = [];

    public string? LastOutput { get; }
}

/// <summary>
/// Typed answers from a model: JSON schema from <typeparamref name="T"/>, parsing, validation, and a repair loop
/// that shows the model its own answer and what is wrong with it. Cheap models get structure right most of the
/// time; the loop catches the rest instead of passing broken content on.
/// </summary>
public static class StructuredOutput
{
    public const int DefaultMaxRepairRounds = 2;
    private const int MaxEchoedChars = 4000;

    private static readonly ActivitySource Source = new(AiTelemetry.SourceName);

    public static JsonSerializerOptions JsonOptions { get; } = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
        TypeInfoResolver = new DefaultJsonTypeInfoResolver(), // result types are plain records; no source generator

        // Umlauts and Cyrillic stay readable ("pünktlich", not "p\u00FCnktlich"): this JSON goes into prompts and
        // jsonb columns, never into HTML, and escaped text costs tokens and reads worse for the model.
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static async Task<StructuredResult<T>> GetObjectAsync<T>(
        this IChatClient client,
        RenderedPrompt prompt,
        ChatOptions? options = null,
        int maxRepairRounds = DefaultMaxRepairRounds,
        Func<T, IEnumerable<string>>? extraChecks = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(prompt);

        // Providers without json_schema support get the schema in the prompt and a plain JSON response format.
        var nativeSchema = client.GetService<AiRoute>()?.NativeJsonSchema ?? true;
        using var activity = Source.StartActivity($"ai structured {typeof(T).Name}");
        activity?.SetTag("memeup.ai.output_type", typeof(T).Name);
        activity?.SetTag("memeup.ai.native_json_schema", nativeSchema);

        var conversation = new List<ChatMessage>(prompt.Messages);
        IReadOnlyList<string> errors = [];
        string? lastOutput = null;

        for (var round = 0; round <= maxRepairRounds; round++)
        {
            var response = await PromptScope.RunAsync(prompt.Template, () =>
                client.GetResponseAsync<T>(conversation, JsonOptions, options, nativeSchema, cancellationToken)).ConfigureAwait(false);

            lastOutput = response.Text;
            errors = response.TryGetResult(out var value) && value is not null
                ? [.. Validate(value), .. extraChecks?.Invoke(value) ?? []]
                : [$"The answer is not valid JSON for the required schema. Return only one JSON value of type {typeof(T).Name}."];

            if (errors.Count == 0)
            {
                activity?.SetTag("memeup.ai.repair_rounds", round);
                return new StructuredResult<T>(value!, round, response);
            }

            activity?.AddEvent(new ActivityEvent("memeup.ai.repair", tags: new ActivityTagsCollection { ["errors"] = errors.Count }));
            conversation.Add(new ChatMessage(ChatRole.Assistant, Truncate(lastOutput)));
            conversation.Add(new ChatMessage(ChatRole.User,
                "Your answer has these problems:\n- " + string.Join("\n- ", errors) +
                "\nReturn the corrected JSON only, keeping everything that was already correct."));
        }

        activity?.SetStatus(ActivityStatusCode.Error, "structured output invalid after repairs");
        throw new StructuredOutputException(
            $"{typeof(T).Name}: invalid after {maxRepairRounds} repair rounds: {string.Join("; ", errors)}", errors, lastOutput);
    }

    /// <summary>DataAnnotations on the object graph's top level plus <see cref="ISelfValidating"/> checks.</summary>
    public static IReadOnlyList<string> Validate(object value)
    {
        ArgumentNullException.ThrowIfNull(value);
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(value, new ValidationContext(value), results, validateAllProperties: true);

        var errors = results.Select(r => r.ErrorMessage ?? "invalid").ToList();
        if (value is ISelfValidating self)
        {
            errors.AddRange(self.Validate());
        }

        return errors;
    }

    private static string Truncate(string text) => text.Length <= MaxEchoedChars ? text : text[..MaxEchoedChars];
}
