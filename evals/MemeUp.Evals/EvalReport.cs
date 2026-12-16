using System.Globalization;
using System.Text;
using MemeUp.AI.Budget;
using MemeUp.AI.Prompts;
using MemeUp.AI.Routing;

namespace MemeUp.Evals;

public sealed record EvalThresholds(double MinPassRate, double MinJudgeMean);

/// <summary>An Eval Run's results: per case, aggregated, and whether it clears the thresholds (the CI gate).</summary>
public sealed record EvalReport(
    DateTimeOffset At,
    string Mode,
    IReadOnlyList<CaseResult> Cases,
    IReadOnlyDictionary<string, string> PromptVersions,
    IReadOnlyList<AiFeatureInfo> Models,
    decimal CostUsd,
    long InputTokens,
    long OutputTokens,
    EvalThresholds Thresholds)
{
    public double PassRate => Cases.Count == 0 ? 0 : Cases.Count(c => c.Passed) / (double)Cases.Count;

    public double? JudgeMean
    {
        get
        {
            var judged = Cases.Where(c => c.Judge is not null).ToList();
            return judged.Count == 0 ? null : judged.Average(c => c.Judge!.Mean);
        }
    }

    public double LatencyP50 => Percentile(0.5);

    public double LatencyP95 => Percentile(0.95);

    public bool Gate => PassRate >= Thresholds.MinPassRate && (JudgeMean is null || JudgeMean >= Thresholds.MinJudgeMean);

    public static EvalReport Create(
        string mode, IReadOnlyList<CaseResult> cases, IPromptLibrary prompts, IAiCatalog catalog,
        IReadOnlyList<AiUsageRecord> usage, EvalThresholds thresholds, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(prompts);
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(usage);
        ArgumentNullException.ThrowIfNull(clock);
        return new EvalReport(
            clock.GetUtcNow(), mode, cases,
            prompts.All.ToDictionary(p => p.Id, p => p.PromptVersion),
            catalog.Features,
            usage.Sum(u => u.CostUsd ?? 0), usage.Sum(u => u.InputTokens), usage.Sum(u => u.OutputTokens),
            thresholds);
    }

    public string ToMarkdown()
    {
        var c = CultureInfo.InvariantCulture;
        var md = new StringBuilder();
        if (Mode == "scripted")
        {
            md.AppendLine("## 🧪 Eval Run (scripted)");
            md.AppendLine();
            md.AppendLine("> Canned model answers: this checks the harness, prompts and scoring, **not quality**. Configure provider secrets to get a live Eval Run.");
        }
        else
        {
            md.AppendLine(c, $"## {(Gate ? "✅" : "❌")} Eval Run ({Mode})");
        }

        md.AppendLine();
        md.AppendLine(c, $"| Pass rate | Judge (1–5) | Cost | Tokens in/out | Latency p50 / p95 |");
        md.AppendLine("|---|---|---|---|---|");
        md.AppendLine(c, $"| **{PassRate:P0}** of {Cases.Count} (min {Thresholds.MinPassRate:P0}) | {(JudgeMean is { } j ? j.ToString("0.00", c) : "—")} (min {Thresholds.MinJudgeMean:0.0}) | ${CostUsd:0.0000} | {InputTokens:N0} / {OutputTokens:N0} | {LatencyP50 / 1000:0.0}s / {LatencyP95 / 1000:0.0}s |");
        md.AppendLine();
        md.AppendLine("| Case | Failed checks | Judge H/K/T/U | Repairs | Latency |");
        md.AppendLine("|---|---|---|---|---|");
        foreach (var r in Cases.OrderBy(r => r.Passed).ThenBy(r => r.Id, StringComparer.Ordinal))
        {
            var failed = r.Error is not null ? $"⚠️ {Escape(r.Error)}" : string.Join(", ", r.Checks.Where(x => !x.Passed).Select(x => x.Note is null ? x.Name : $"{x.Name} ({x.Note})"));
            var judge = r.Judge is { } v ? $"{v.HumourAccuracy}/{v.KulturnotizAccuracy}/{v.TaskQuality}/{v.UkrainianQuality}" : "—";
            md.AppendLine(c, $"| {(r.Passed ? "✅" : "❌")} `{r.Id}` | {(failed.Length == 0 ? "—" : failed)} | {judge} | {r.RepairRounds} | {r.LatencyMs / 1000:0.0}s |");
        }

        md.AppendLine();
        md.AppendLine("<details><summary>Prompts and models</summary>");
        md.AppendLine();
        foreach (var (id, version) in PromptVersions.OrderBy(p => p.Key, StringComparer.Ordinal))
        {
            md.AppendLine(c, $"- prompt `{version}`");
        }

        foreach (var model in Models.Where(m => m.Configured))
        {
            md.AppendLine(c, $"- {model.Feature}: `{model.Provider}/{model.Model}`");
        }

        md.AppendLine();
        md.AppendLine("</details>");
        return md.ToString();
    }

    private double Percentile(double p)
    {
        var sorted = Cases.Select(r => r.LatencyMs).Order().ToArray();
        return sorted.Length == 0 ? 0 : sorted[(int)Math.Min(sorted.Length - 1, Math.Ceiling(p * sorted.Length) - 1)];
    }

    private static string Escape(string text) => text.Replace("|", "\\|", StringComparison.Ordinal).ReplaceLineEndings(" ");
}
