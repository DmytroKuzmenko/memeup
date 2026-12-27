using System.Text.Json;
using MemeUp.AI.Budget;
using MemeUp.AI.Prompts;
using MemeUp.AI.Routing;
using MemeUp.AI.Structured;
using MemeUp.Evals;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

// dotnet run --project evals/MemeUp.Evals -- [--mode live|scripted] [--golden path] [--out dir]
//   [--filter id-substring] [--no-judge] [--min-pass 0.8] [--min-judge 3.5] [--max-cost 1.00]
// Live mode reads AI__… settings (providers, keys, routes for CardGeneration, TaskGeneration, Critic) from the environment.
var options = EvalOptions.Parse(args);

var builder = Host.CreateApplicationBuilder();
var redactor = KeyRedactor.From(builder.Configuration);
redactor.GuardConsole(); // before the host creates its console logger
builder.Configuration["AI:Budget:DailyUsdTotal"] = options.MaxCost.ToString(System.Globalization.CultureInfo.InvariantCulture);
builder.Configuration["AI:Budget:DefaultDailyUsdPerFeature"] = options.MaxCost.ToString(System.Globalization.CultureInfo.InvariantCulture);
var usage = new InMemoryAiUsageStore();
builder.Services.AddSingleton<IAiUsageStore>(usage);
builder.AddMemeUpAI();
if (options.Mode == "scripted")
{
    ScriptedModels.Register(builder.Services);
}

using var host = builder.Build();
var prompts = host.Services.GetRequiredService<IPromptLibrary>();
var runner = new EvalRunner(host.Services, prompts);
var cases = GoldenCase.Load(options.Golden).Where(c => options.Filter is null || c.Id.Contains(options.Filter, StringComparison.Ordinal)).ToList();

Console.WriteLine($"Eval Run ({options.Mode}): {cases.Count} cases");
var results = new List<CaseResult>();
foreach (var golden in cases)
{
    var result = redactor.Redact(await runner.RunAsync(golden, judge: !options.NoJudge, CancellationToken.None));
    results.Add(result);
    Console.WriteLine($"  {(result.Passed ? "pass" : "FAIL")}  {golden.Id}  {result.Error ?? string.Join(", ", result.Checks.Where(c => !c.Passed).Select(c => c.Name))}");
}

var report = EvalReport.Create(options.Mode, results, prompts, host.Services.GetRequiredService<IAiCatalog>(), usage.Records,
    new EvalThresholds(options.MinPass, options.MinJudge), TimeProvider.System);

Directory.CreateDirectory(options.Out);
await File.WriteAllTextAsync(Path.Combine(options.Out, "eval-report.md"), report.ToMarkdown());
await File.WriteAllTextAsync(Path.Combine(options.Out, "eval-report.json"), JsonSerializer.Serialize(report, new JsonSerializerOptions(StructuredOutput.JsonOptions) { WriteIndented = true }));
Console.WriteLine($"Pass rate {report.PassRate:P0}, judge {report.JudgeMean?.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) ?? "-"}, cost ${report.CostUsd:0.0000} → {options.Out}");

// Scripted runs check the plumbing, not quality, so only live runs can fail the build on quality.
return options.Mode == "scripted" || report.Gate ? 0 : 1;

internal sealed record EvalOptions(string Mode, string Golden, string Out, string? Filter, bool NoJudge, double MinPass, double MinJudge, decimal MaxCost)
{
    public static EvalOptions Parse(string[] args)
    {
        string? Get(string name) => Array.IndexOf(args, name) is var i and >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        var ci = System.Globalization.CultureInfo.InvariantCulture;
        return new EvalOptions(
            Get("--mode") ?? "live",
            Get("--golden") ?? Path.Combine("evals", "golden-set.jsonl"),
            Get("--out") ?? Path.Combine("evals", "out"),
            Get("--filter"),
            args.Contains("--no-judge"),
            double.Parse(Get("--min-pass") ?? "0.8", ci),
            double.Parse(Get("--min-judge") ?? "3.5", ci),
            decimal.Parse(Get("--max-cost") ?? "1.00", ci));
    }
}
