using System.Text.Json;
using System.Text.Json.Nodes;
using MemeUp.AI.Budget;
using MemeUp.AI.Prompts;
using MemeUp.AI.Routing;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace MemeUp.AI.Tests;

public sealed class PromptTests
{
    private const string Sample = """
        ---
        id: sample
        version: 2
        feature: Tutor
        description: test
        ---

        ## System

        You explain {{topic}}.

        ## User

        Explain {{topic}} to a {{level}} learner.
        """;

    [Fact]
    public void Parses_metadata_sections_and_placeholders()
    {
        var prompt = PromptTemplate.Parse("sample.md", Sample);

        Assert.Equal(("sample", 2, AiFeature.Tutor), (prompt.Id, prompt.Version, prompt.Feature));
        Assert.Equal(["level", "topic"], prompt.Placeholders);
        Assert.Matches(@"^sample@2#[0-9a-f]{12}$", prompt.PromptVersion);
    }

    [Fact]
    public void Renders_system_and_user_messages()
    {
        var rendered = PromptTemplate.Parse("sample.md", Sample).Render(new Dictionary<string, string> { ["topic"] = "Pfand", ["level"] = "B1" });

        Assert.Equal(ChatRole.System, rendered.Messages[0].Role);
        Assert.Equal("You explain Pfand.", rendered.Messages[0].Text);
        Assert.Equal("Explain Pfand to a B1 learner.", rendered.Messages[1].Text);
    }

    [Theory]
    [InlineData("topic")] // level missing
    [InlineData("topic,level,extra")] // unknown variable
    public void Rendering_is_strict_about_variables(string names)
    {
        var variables = names.Split(',').ToDictionary(n => n, _ => "x");

        Assert.Throws<PromptRenderException>(() => PromptTemplate.Parse("sample.md", Sample).Render(variables));
    }

    [Fact]
    public void The_hash_ignores_line_endings_but_not_content()
    {
        var unix = PromptTemplate.Parse("a", Sample);
        var windows = PromptTemplate.Parse("a", Sample.ReplaceLineEndings("\r\n"));
        var edited = PromptTemplate.Parse("a", Sample.Replace("explain", "describe", StringComparison.Ordinal));

        Assert.Equal(unix.ContentHash, windows.ContentHash);
        Assert.NotEqual(unix.ContentHash, edited.ContentHash);
    }

    [Theory]
    [InlineData("no front matter at all")]
    [InlineData("---\nid: x\nversion: 1\nfeature: Nope\n---\n## System\na\n## User\nb")]
    [InlineData("---\nid: x\nversion: zero\nfeature: Tutor\n---\n## System\na\n## User\nb")]
    public void Malformed_files_are_rejected(string content) =>
        Assert.Throws<FormatException>(() => PromptTemplate.Parse("bad.md", content));

    [Fact]
    public void Every_repository_prompt_is_embedded_and_valid()
    {
        var library = new EmbeddedPromptLibrary();

        Assert.NotEmpty(library.All);
        Assert.Equal(AiFeature.CardGeneration, library.Find("meme-card").Feature);
        Assert.All(library.All, p => Assert.NotEmpty(p.System));
    }

    [Fact]
    public async Task The_prompt_version_is_recorded_on_the_span_and_in_usage()
    {
        using var collector = new SpanCollector();
        var builder = Host.CreateApplicationBuilder();
        builder.Configuration.Sources.Clear();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["AI:Providers:p:Endpoint"] = "https://p.example/v1",
            ["AI:Features:Tutor:Provider"] = "p",
            ["AI:Features:Tutor:Model"] = "m",
            ["AI:Pricing:Models:m:InputPerMillion"] = "0",
            ["AI:Pricing:Models:m:OutputPerMillion"] = "0",
        });
        var usage = new InMemoryAiUsageStore();
        builder.Services.AddSingleton<IAiUsageStore>(usage);
        builder.AddMemeUpAI();
        var handler = new FakeProviderHandler();
        builder.Services.AddHttpClient(AiRegistration.HttpClientName("p")).ConfigurePrimaryHttpMessageHandler(() => handler);
        using var host = builder.Build();

        var prompt = PromptTemplate.Parse("sample.md", Sample);
        var tutor = host.Services.GetRequiredKeyedService<IChatClient>(AiFeature.Tutor);
        await tutor.GetResponseAsync(prompt.Render(new Dictionary<string, string> { ["topic"] = "Kehrwoche", ["level"] = "B1" }));

        var feature = Assert.Single(collector.Spans, s => s.GetTagItem("memeup.ai.feature") is not null);
        Assert.Equal(prompt.PromptVersion, feature.GetTagItem("memeup.prompt.version"));
        Assert.Equal(prompt.PromptVersion, Assert.Single(usage.Records).PromptVersion);
        Assert.Null(handler.Requests[0].Body["memeup"]); // nothing extra is sent to the provider
    }
}

/// <summary>
/// prompts/prompts.lock.json pins each prompt's content hash to its version, so a prompt cannot change silently:
/// edits need a version bump, which is what Eval Runs and traces compare.
/// </summary>
public sealed class PromptLockTests
{
    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };

    private static string LockPath()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "MemeUp.slnx")))
        {
            dir = dir.Parent;
        }

        return Path.Combine(dir?.FullName ?? throw new DirectoryNotFoundException("repo root"), "prompts", "prompts.lock.json");
    }

    [Fact]
    public void Prompts_match_the_lock_file()
    {
        var prompts = new EmbeddedPromptLibrary().All.OrderBy(p => p.Id, StringComparer.Ordinal).ToList();
        var path = LockPath();

        if (Environment.GetEnvironmentVariable("UPDATE_PROMPT_LOCK") == "1")
        {
            var updated = new JsonObject();
            foreach (var p in prompts)
            {
                updated[p.Id] = new JsonObject { ["version"] = p.Version, ["hash"] = p.ContentHash };
            }

            File.WriteAllText(path, updated.ToJsonString(Indented) + "\n");
        }

        var locked = File.Exists(path) ? JsonNode.Parse(File.ReadAllText(path))!.AsObject() : [];
        var problems = new List<string>();
        foreach (var p in prompts)
        {
            if (locked[p.Id] is not JsonObject entry)
            {
                problems.Add($"{p.Id}: not in the lock file");
                continue;
            }

            var (version, hash) = (entry["version"]!.GetValue<int>(), entry["hash"]!.GetValue<string>());
            if (hash != p.ContentHash && version == p.Version)
            {
                problems.Add($"{p.Id}: content changed but version is still {p.Version}; bump it");
            }
            else if (hash != p.ContentHash || version != p.Version)
            {
                problems.Add($"{p.Id}: lock is stale (locked v{version}, file v{p.Version})");
            }
        }

        problems.AddRange(locked.Select(e => e.Key).Except(prompts.Select(p => p.Id)).Select(id => $"{id}: in the lock but the prompt is gone"));

        Assert.True(problems.Count == 0,
            string.Join("\n", problems) + "\nUpdate with: UPDATE_PROMPT_LOCK=1 dotnet test tests/MemeUp.AI.Tests --filter PromptLock");
    }
}
