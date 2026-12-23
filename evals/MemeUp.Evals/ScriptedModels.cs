using System.Text.RegularExpressions;
using MemeUp.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;

namespace MemeUp.Evals;

/// <summary>
/// Canned, valid answers per stage for <c>--mode scripted</c>: exercises the harness, prompts and scoring in CI
/// without provider keys. Not a quality signal.
/// </summary>
public static partial class ScriptedModels
{
    public static void Register(IServiceCollection services)
    {
        services.AddKeyedSingleton<IChatClient>(AiFeature.CardGeneration, new Scripted(CardFor));
        services.AddKeyedSingleton<IChatClient>(AiFeature.TaskGeneration, new Scripted(_ => Tasks));
        services.AddKeyedSingleton<IChatClient>(AiFeature.Critic, new Scripted(_ => Judge));
    }

    private const string Tasks = """
        {"tasks":[
          {"type":"TextChoice","prompt":"Was ist richtig?","options":[{"label":"A","isCorrect":true,"correctAnswer":null},{"label":"B","isCorrect":false,"correctAnswer":null},{"label":"C","isCorrect":false,"correctAnswer":null}],"explanation":{"en":"Scripted.","uk":"Пояснення.","de":"Erklärung."}},
          {"type":"GapFill","prompt":"Das ist ___.","options":[{"label":"___","isCorrect":false,"correctAnswer":"lustig"}],"explanation":{"en":"Scripted.","uk":"Пояснення.","de":"Erklärung."}},
          {"type":"Matching","prompt":"Was passt?","options":[{"label":"Zug","isCorrect":false,"correctAnswer":"train"},{"label":"Wetter","isCorrect":false,"correctAnswer":"weather"}],"explanation":{"en":"Scripted.","uk":"Пояснення.","de":"Erklärung."}},
          {"type":"CaptionIt","prompt":"Schreib eine neue Bildunterschrift.","options":[],"explanation":{"en":"Keep the joke.","uk":"Збережи жарт.","de":"Behalte den Witz."},"rubric":"German; keeps the joke about lateness.","referenceAnswer":"Pünktlich? Das muss ein Traum sein."}
        ]}
        """;

    private const string Judge = """{"humourAccuracy":3,"kulturnotizAccuracy":3,"taskQuality":3,"ukrainianQuality":3,"issues":["scripted"]}""";

    private static string CardFor(IList<ChatMessage> messages)
    {
        var transcript = TranscriptLine().Match(messages[^1].Text) is { Success: true } m ? m.Groups[1].Value.Trim() : "Text";
        var escaped = System.Text.Json.JsonSerializer.Serialize(transcript);
        return $$"""
            {"transcript":{{escaped}},
             "en":{"translation":"Scripted translation.","humour":"Scripted explanation of why this is funny for Germans.","kulturnotiz":null},
             "uk":{"translation":"Переклад.","humour":"Пояснення жарту для учнів.","kulturnotiz":null},
             "de":{"translation":"Übersetzung.","humour":"Erklärung des Witzes.","kulturnotiz":null},
             "vocabulary":[{"term":"Wort","meaning":"word","note":null}],
             "grammarFocus":null,"cefrLevel":"B1","sourceUncertain":true}
            """;
    }

    [GeneratedRegex(@"verbatim\):\s*\n(.*?)\n\s*\nScene", RegexOptions.Singleline)]
    private static partial Regex TranscriptLine();

    private sealed class Scripted(Func<IList<ChatMessage>, string> reply) : IChatClient
    {
        public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
            Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, reply([.. messages]))) { ModelId = "scripted" });

        public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose()
        {
        }
    }
}
