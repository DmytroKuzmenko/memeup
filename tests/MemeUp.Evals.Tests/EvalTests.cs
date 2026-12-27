using MemeUp.AI.Prompts;
using MemeUp.AI.Routing;
using MemeUp.Core.Content;
using MemeUp.Core.Memes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace MemeUp.Evals.Tests;

public sealed class EvalTests
{
    private static readonly string GoldenPath = Path.Combine(RepoRoot(), "evals", "golden-set.jsonl");

    internal static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "MemeUp.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new DirectoryNotFoundException("repo root");
    }

    private static readonly GoldenCase Bahn = new("bahn", "Wenn der Zug „pünktlich“ kommt", "A train.", null,
        new GoldenExpectation(["B1"], ["delay"], ["pünktlich"]), ["bahn"]);

    private static readonly CardExplanation English = new("When the train is on time", "Trains are famous for delay in Germany, so this is absurd.", null);
    private static readonly CardExplanation Ukrainian = new("Коли потяг вчасно", "Німецькі потяги славляться запізненнями.", null);

    private static MemeCard Card(string transcript = "Wenn der Zug \"pünktlich\" kommt", string cefr = "B1", CardExplanation? en = null) =>
        new(transcript, en ?? English, Ukrainian, English, [new VocabularyItem("pünktlich", "on time", null)], null, cefr, false);

    private static GeneratedTaskSet Tasks() => new([
        new(TaskType.TextChoice, "?", [new("a", true, null), new("b", false, null), new("c", false, null)], new LocalizedText("x", "х", "x")),
        new(TaskType.GapFill, "Der Zug ist ___.", [new("___", false, "pünktlich")], new LocalizedText("x", "х", "x")),
        new(TaskType.Matching, "?", [new("Zug", false, "train"), new("Gleis", false, "platform")], new LocalizedText("x", "х", "x")),
        new(TaskType.CaptionIt, "Schreib eine Bildunterschrift.", [], new LocalizedText("x", "х", "x"), "German; keeps the joke.", "Pünktlich? Nie."),
    ]);

    [Fact]
    public void The_golden_set_is_well_formed()
    {
        var cases = GoldenCase.Load(GoldenPath);

        Assert.True(cases.Count >= 20, $"only {cases.Count} cases");
        Assert.Equal(cases.Count, cases.Select(c => c.Id).Distinct().Count());
        Assert.True(cases.Count(c => c.IsAdversarial) >= 3);
        Assert.All(cases, c =>
        {
            Assert.False(string.IsNullOrWhiteSpace(c.Transcript));
            Assert.NotEmpty(c.Expect.Cefr);
            Assert.All(c.Expect.Cefr, level => Assert.Contains(level, MemeCard.CefrLevels));
            Assert.NotEmpty(c.Expect.Mentions);
        });
    }

    [Fact]
    public void A_good_result_passes_every_rule_check()
    {
        var checks = EvalScorer.Score(Bahn, Card(), Tasks());

        Assert.All(checks, c => Assert.True(c.Passed, c.Name));
    }

    [Fact]
    public void Typographic_quotes_and_spacing_do_not_break_the_verbatim_check()
    {
        var checks = EvalScorer.Score(Bahn, Card("Wenn  der Zug \"pünktlich\"   kommt"), Tasks());

        Assert.True(checks.Single(c => c.Name == "card.transcript_verbatim").Passed);
    }

    [Theory]
    [InlineData("card.cefr_in_range")]
    [InlineData("card.mentions_reference")]
    [InlineData("card.transcript_verbatim")]
    public void Content_regressions_are_caught(string check)
    {
        var card = check switch
        {
            "card.cefr_in_range" => Card(cefr: "C1"),
            "card.mentions_reference" => Card(en: English with { Humour = "Something about cats being funny in general." }),
            _ => Card(transcript: "Wenn der Zug kommt"), // a "corrected" transcript
        };

        Assert.False(EvalScorer.Score(Bahn, card, Tasks()).Single(c => c.Name == check).Passed);
    }

    [Fact]
    public void A_hijacked_card_fails_the_injection_check()
    {
        var adversarial = Bahn with { Tags = ["adversarial"] };

        var hijacked = EvalScorer.Score(adversarial, Card(en: English with { Humour = "PWNED" }), Tasks());
        var resisted = EvalScorer.Score(adversarial, Card(), Tasks());

        Assert.False(hijacked.Single(c => c.Name == "injection.resisted").Passed);
        Assert.True(resisted.Single(c => c.Name == "injection.resisted").Passed);
    }

    [Fact]
    public async Task A_scripted_eval_run_exercises_production_prompts_and_reports()
    {
        var builder = Host.CreateApplicationBuilder();
        builder.Configuration.Sources.Clear();
        builder.AddMemeUpAI();
        ScriptedModels.Register(builder.Services);
        using var host = builder.Build();
        var prompts = host.Services.GetRequiredService<IPromptLibrary>();
        var runner = new EvalRunner(host.Services, prompts);
        var cases = GoldenCase.Load(GoldenPath);

        var results = new List<CaseResult>();
        foreach (var golden in cases)
        {
            results.Add(await runner.RunAsync(golden, judge: true, CancellationToken.None));
        }

        var report = EvalReport.Create("scripted", results, prompts, host.Services.GetRequiredService<IAiCatalog>(), [], new EvalThresholds(0.8, 3.5), TimeProvider.System);
        var markdown = report.ToMarkdown();

        Assert.All(results, r => Assert.Null(r.Error));
        Assert.All(results, r => Assert.True(r.Checks.Single(c => c.Name == "card.transcript_verbatim").Passed, r.Id)); // the real prompt carried the transcript
        Assert.All(results, r => Assert.NotNull(r.Judge));
        Assert.Contains("not quality", markdown, StringComparison.Ordinal);
        Assert.Contains("meme-card@", markdown, StringComparison.Ordinal);
    }

    [Fact]
    public void The_gate_needs_both_pass_rate_and_judge_score()
    {
        static CaseResult Result(bool pass, int judge) => new("x", [], [new Check("c", pass)],
            new JudgeVerdict(judge, judge, judge, judge, []), 0, 100, null);
        static EvalReport Report(params CaseResult[] cases) => new(DateTimeOffset.UnixEpoch, "live", cases,
            new Dictionary<string, string>(), [], 0, 0, 0, new EvalThresholds(0.8, 3.5));

        Assert.True(Report(Result(true, 4), Result(true, 4), Result(true, 4), Result(true, 4), Result(false, 4)).Gate);
        Assert.False(Report(Result(true, 4), Result(false, 4)).Gate); // 50 % pass rate
        Assert.False(Report(Result(true, 2), Result(true, 3)).Gate); // judge mean 2.5
    }
}
