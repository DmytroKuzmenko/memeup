using System.ComponentModel.DataAnnotations;
using MemeUp.AI.Prompts;
using MemeUp.AI.Routing;
using MemeUp.AI.Structured;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace MemeUp.AI.Tests;

public sealed record JokeCard([property: Required] string Transcript, string CefrLevel, IReadOnlyList<string> Vocabulary) : ISelfValidating
{
    public IEnumerable<string> Validate()
    {
        if (CefrLevel is not ("A2" or "B1" or "B2" or "C1"))
        {
            yield return $"cefrLevel must be one of A2, B1, B2, C1 (got '{CefrLevel}').";
        }

        if (Vocabulary is not { Count: > 0 })
        {
            yield return "vocabulary needs at least one entry.";
        }
    }
}

public sealed class StructuredOutputTests
{
    private const string Valid = """{"transcript":"Zug fällt aus","cefrLevel":"B1","vocabulary":["ausfallen"]}""";

    private static readonly PromptTemplate Prompt = PromptTemplate.Parse("t.md", """
        ---
        id: joke-card
        version: 1
        feature: CardGeneration
        ---
        ## System
        Explain memes.
        ## User
        Meme: {{meme}}
        """);

    private static (IHost Host, FakeProviderHandler Provider) Build(bool nativeSchema = true)
    {
        var builder = Host.CreateApplicationBuilder();
        builder.Configuration.Sources.Clear();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["AI:Providers:p:Endpoint"] = "https://p.example/v1",
            ["AI:Features:CardGeneration:Provider"] = "p",
            ["AI:Features:CardGeneration:Model"] = "m",
            ["AI:Pricing:Models:m:InputPerMillion"] = "0",
            ["AI:Pricing:Models:m:OutputPerMillion"] = "0",
            ["AI:Features:CardGeneration:NativeJsonSchema"] = nativeSchema.ToString(),
        });
        builder.AddMemeUpAI();
        var provider = new FakeProviderHandler(Valid);
        builder.Services.AddHttpClient(AiRegistration.HttpClientName("p")).ConfigurePrimaryHttpMessageHandler(() => provider);
        return (builder.Build(), provider);
    }

    private static Task<StructuredResult<JokeCard>> AskAsync(IHost host) =>
        host.Services.GetRequiredKeyedService<IChatClient>(AiFeature.CardGeneration)
            .GetObjectAsync<JokeCard>(Prompt.Render(new Dictionary<string, string> { ["meme"] = "Zug fällt aus" }));

    [Fact]
    public async Task A_valid_answer_is_parsed_with_a_native_json_schema()
    {
        var (host, provider) = Build();
        using var _ = host;

        var result = await AskAsync(host);

        Assert.Equal((0, "B1"), (result.RepairRounds, result.Value.CefrLevel));
        Assert.Equal("json_schema", provider.Requests[0].Body["response_format"]!["type"]!.GetValue<string>());
    }

    [Fact]
    public async Task Broken_json_is_repaired_by_showing_the_model_its_answer()
    {
        var (host, provider) = Build();
        using var _ = host;
        provider.ReplyFor = i => i == 0 ? "Sure! Here is the card: {transcript: oops" : null;

        var result = await AskAsync(host);

        Assert.Equal(1, result.RepairRounds);
        var repair = provider.Requests[1].Body["messages"]!.AsArray();
        Assert.Contains(repair, m => m!["role"]!.GetValue<string>() == "assistant" && m["content"]!.ToJsonString().Contains("oops", StringComparison.Ordinal));
        Assert.Contains("not valid JSON", repair[^1]!["content"]!.ToJsonString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Domain_validation_errors_are_sent_back_for_repair()
    {
        var (host, provider) = Build();
        using var _ = host;
        provider.ReplyFor = i => i == 0 ? """{"transcript":"x","cefrLevel":"Z9","vocabulary":[]}""" : null;

        var result = await AskAsync(host);

        var feedback = provider.Requests[1].Body["messages"]!.AsArray()[^1]!["content"]!.ToJsonString();
        Assert.Equal(1, result.RepairRounds);
        Assert.Contains("cefrLevel must be one of", feedback, StringComparison.Ordinal);
        Assert.Contains("vocabulary needs at least one entry", feedback, StringComparison.Ordinal);
    }

    [Fact]
    public async Task It_gives_up_after_the_repair_budget_with_the_errors()
    {
        var (host, provider) = Build();
        using var _ = host;
        provider.ReplyFor = _ => "never json";

        var error = await Assert.ThrowsAsync<StructuredOutputException>(() => AskAsync(host));

        Assert.Equal(1 + StructuredOutput.DefaultMaxRepairRounds, provider.Requests.Count);
        Assert.Equal("never json", error.LastOutput);
        Assert.NotEmpty(error.Errors);
    }

    [Fact]
    public async Task Providers_without_json_schema_get_the_schema_in_the_prompt()
    {
        var (host, provider) = Build(nativeSchema: false);
        using var _ = host;

        await AskAsync(host);

        var body = provider.Requests[0].Body;
        Assert.NotEqual("json_schema", body["response_format"]?["type"]?.GetValue<string>());
        Assert.Contains("cefrLevel", body["messages"]!.ToJsonString(), StringComparison.Ordinal);
    }
}
