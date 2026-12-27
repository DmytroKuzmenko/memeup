using System.Text;
using Microsoft.Extensions.Configuration;

namespace MemeUp.Evals;

/// <summary>
/// Removes configured keys from text. Providers may repeat the key they were sent in an error message, and an Eval Run
/// prints such messages and posts them on the pull request, where GitHub does not mask secrets.
/// </summary>
public sealed class KeyRedactor(IEnumerable<string?> keys)
{
    /// <summary>Shorter values are placeholders of local servers ("none"); replacing them would garble the text.</summary>
    private const int MinLength = 8;

    private readonly string[] _keys = [.. keys.OfType<string>().Select(k => k.Trim()).Where(k => k.Length >= MinLength).Distinct().OrderByDescending(k => k.Length)];

    public static KeyRedactor From(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        return new KeyRedactor(configuration.GetSection("AI:Providers").GetChildren().Select(p => p["ApiKey"])
            .Append(configuration["Langfuse:SecretKey"]));
    }

    public string Redact(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return _keys.Aggregate(text, (current, key) => current.Replace(key, "[redacted]", StringComparison.Ordinal));
    }

    public CaseResult Redact(CaseResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        return result.Error is null ? result : result with { Error = Redact(result.Error) };
    }

    /// <summary>Everything printed from now on, log messages included, goes through <see cref="Redact(string)"/>.</summary>
    public void GuardConsole()
    {
        Console.SetOut(new Writer(Console.Out, this));
        Console.SetError(new Writer(Console.Error, this));
    }

    private sealed class Writer(TextWriter inner, KeyRedactor redactor) : TextWriter
    {
        public override Encoding Encoding => inner.Encoding;

        public override void Write(char value) => inner.Write(value);

        public override void Write(char[] buffer, int index, int count) => inner.Write(redactor.Redact(new string(buffer, index, count)));

        public override void Write(string? value) => inner.Write(value is null ? null : redactor.Redact(value));

        public override void WriteLine(string? value) => inner.WriteLine(value is null ? null : redactor.Redact(value));

        public override void Flush() => inner.Flush();
    }
}
