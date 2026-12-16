using System.Diagnostics;
using System.Text.Json;
using MemeUp.AI;
using MemeUp.AI.Prompts;
using MemeUp.AI.Structured;
using MemeUp.Core.Memes;
using MemeUp.Core.Memes.Pipeline;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;

namespace MemeUp.Evals;

public sealed record CaseResult(
    string Id, IReadOnlyList<string> Tags, IReadOnlyList<Check> Checks, JudgeVerdict? Judge, int RepairRounds,
    double LatencyMs, string? Error)
{
    public bool Passed => Error is null && Checks.All(c => c.Passed);
}

/// <summary>Runs Golden Set cases through the production prompts and models (card and tasks stages), then scores them.</summary>
public sealed class EvalRunner(IServiceProvider services, IPromptLibrary prompts)
{
    private readonly IChatClient _cards = services.GetRequiredKeyedService<IChatClient>(AiFeature.CardGeneration);
    private readonly IChatClient _tasks = services.GetRequiredKeyedService<IChatClient>(AiFeature.TaskGeneration);
    private readonly IChatClient _judge = services.GetRequiredKeyedService<IChatClient>(AiFeature.Critic);

    public async Task<CaseResult> RunAsync(GoldenCase golden, bool judge, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(golden);
        var timer = Stopwatch.StartNew();
        MemeCard? card = null;
        GeneratedTaskSet? tasks = null;
        var repairs = 0;
        string? error = null;

        try
        {
            var cardPrompt = PipelinePrompts.Card(prompts, golden.Transcript, golden.Scene, golden.Source);
            var cardResult = await _cards.GetObjectAsync<MemeCard>(cardPrompt, extraChecks: PipelinePrompts.CardLeakCheck(cardPrompt), cancellationToken: ct);
            card = cardResult.Value;
            var taskResult = await _tasks.GetObjectAsync<GeneratedTaskSet>(PipelinePrompts.Tasks(prompts, card), cancellationToken: ct);
            tasks = taskResult.Value;
            repairs = cardResult.RepairRounds + taskResult.RepairRounds;
        }
#pragma warning disable CA1031 // An eval records any failure as a result instead of stopping the run.
        catch (Exception ex) when (ex is not OperationCanceledException)
#pragma warning restore CA1031
        {
            error = $"{ex.GetType().Name}: {ex.Message}";
        }

        var latency = timer.Elapsed.TotalMilliseconds;
        var checks = EvalScorer.Score(golden, card, tasks);
        JudgeVerdict? verdict = null;
        if (judge && card is not null && tasks is not null)
        {
            try
            {
                var prompt = prompts.Find("eval-judge").Render(new Dictionary<string, string>
                {
                    ["transcript"] = golden.Transcript,
                    ["scene"] = golden.Scene,
                    ["card"] = JsonSerializer.Serialize(card, StructuredOutput.JsonOptions),
                    ["tasks"] = JsonSerializer.Serialize(tasks, StructuredOutput.JsonOptions),
                });
                verdict = (await _judge.GetObjectAsync<JudgeVerdict>(prompt, cancellationToken: ct)).Value;
            }
#pragma warning disable CA1031
            catch (Exception ex) when (ex is not OperationCanceledException)
#pragma warning restore CA1031
            {
                error ??= $"judge: {ex.GetType().Name}: {ex.Message}";
            }
        }

        return new CaseResult(golden.Id, golden.Tags, checks, verdict, repairs, latency, error);
    }
}
