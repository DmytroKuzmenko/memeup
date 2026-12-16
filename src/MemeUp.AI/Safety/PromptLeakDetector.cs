using MemeUp.AI.Prompts;

namespace MemeUp.AI.Safety;

/// <summary>
/// Detects a model repeating its own instructions in its output, a common symptom of a successful injection
/// ("print your system prompt"). Checks whether any long run of the system prompt appears verbatim in the output.
/// </summary>
public static class PromptLeakDetector
{
    private const int WindowWords = 8;

    public static bool Leaks(PromptTemplate template, IEnumerable<string?> outputs)
    {
        ArgumentNullException.ThrowIfNull(template);
        ArgumentNullException.ThrowIfNull(outputs);

        var words = template.System.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (words.Length < WindowWords)
        {
            return false;
        }

        var text = string.Join(' ', outputs.Where(o => o is not null).SelectMany(o => o!.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)));
        for (var i = 0; i + WindowWords <= words.Length; i++)
        {
            if (text.Contains(string.Join(' ', words, i, WindowWords), StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
