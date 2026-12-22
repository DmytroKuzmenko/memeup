using System.Net;
using System.Net.Http.Json;
using MemeUp.AI;
using MemeUp.AI.Routing;
using MemeUp.Api.Features.Curator;
using MemeUp.Api.Features.Game;
using MemeUp.Api.Features.Takedown;
using MemeUp.Api.Tests.Infrastructure;
using MemeUp.Core.Content;
using MemeUp.Core.Memes;
using Microsoft.EntityFrameworkCore;

namespace MemeUp.Api.Tests;

[Collection(ApiTestGroup.Name)]
public sealed class FallbackIllustrationTests(ApiFactory api)
{
    private const string Brief = """{"scene":"A commuter with a coffee cup stares at an empty platform, the train already leaving.","caption":"Wenn der Zug pünktlich kommt"}""";

    private async Task<(HttpClient Curator, MemeDetailDto Meme)> ReviewableMemeAsync()
    {
        api.Analysis.Reset();
        api.Cards.Reset();
        api.Tasks.Reset();
        api.Critic.Reset();
        api.Images.Reset();
        var curator = await api.SignInAsCuratorAsync();
        var image = await GameClient.ReadAsync<MediaDto>(await CuratorTests.Upload(curator, TestImages.UniquePng(), "m.png"));
        var submitted = await GameClient.ReadAsync<MemeSummaryDto>(await curator.PostAsJsonAsync(
            "/api/curator/memes", new SubmitMemeRequest("https://example.de/meme", image.Url, "Loriot, Das Frühstücksei"), GameClient.Json));
        await api.DrainPipelineAsync();
        return (curator, await GameClient.ReadAsync<MemeDetailDto>(await curator.GetAsync($"/api/curator/memes/{submitted.Id}")));
    }

    private static Task<HttpResponseMessage> CreateAsync(HttpClient curator, Guid memeId, string? caption = null) =>
        curator.PostAsJsonAsync($"/api/curator/memes/{memeId}/fallback", new CreateFallbackRequest(caption), GameClient.Json);

    [Fact]
    public async Task A_neutral_scene_is_drawn_with_the_caption_and_selected_for_learners()
    {
        var (curator, meme) = await ReviewableMemeAsync();
        api.Cards.Reply = _ => Brief;

        var fallback = await GameClient.ReadAsync<FallbackIllustrationDto>(await CreateAsync(curator, meme.Id));

        Assert.True(fallback.Generated);
        Assert.Equal("Wenn der Zug pünktlich kommt", fallback.Caption);
        var prompt = Assert.Single(api.Images.Prompts);
        Assert.Contains("A commuter with a coffee cup", prompt, StringComparison.Ordinal);
        Assert.Contains("Not in the style of any artist", prompt, StringComparison.Ordinal);
        Assert.DoesNotContain("Loriot", prompt, StringComparison.Ordinal);
        var served = await api.CreateClient().GetAsync(fallback.ImageUrl);
        Assert.Equal("image/webp", served.Content.Headers.ContentType!.MediaType);

        var updated = await GameClient.ReadAsync<MemeDetailDto>(await curator.GetAsync($"/api/curator/memes/{meme.Id}"));
        Assert.Equal((fallback.ImageUrl, true), (updated.FallbackImageUrl, updated.UseFallbackIllustration));
    }

    [Fact]
    public async Task Learners_get_the_fallback_when_the_curator_chose_it()
    {
        var (curator, meme) = await ReviewableMemeAsync();
        api.Cards.Reply = _ => Brief;
        var fallback = await GameClient.ReadAsync<FallbackIllustrationDto>(await CreateAsync(curator, meme.Id));
        var withFallback = await GameClient.ReadAsync<MemeDetailDto>(await curator.GetAsync($"/api/curator/memes/{meme.Id}"));
        var theme = await GameClient.ReadAsync<ThemeDto>(await curator.PostAsJsonAsync("/api/curator/themes", new ThemeRequest("Bahn", null, PublishStatus.Published), GameClient.Json));
        var level = await GameClient.ReadAsync<LevelDto>(await curator.PostAsJsonAsync($"/api/curator/themes/{theme.Id}/levels", new LevelRequest("Fallback", null, null, null, PublishStatus.Draft), GameClient.Json));

        await GameClient.ReadAsync<ApprovedMemeDto>(await curator.PostAsJsonAsync($"/api/curator/memes/{meme.Id}/approve",
            new ApproveMemeRequest(level.Id, [0], Publish: true, withFallback.Version), GameClient.Json));

        var task = await api.QueryAsync(db => db.Tasks.SingleAsync(t => t.LevelId == level.Id));
        Assert.Equal(fallback.ImageUrl, task.ImageUrl);
        Assert.Equal("https://example.de/meme", task.ImageSourceUrl); // the quote still credits its source

        // A takedown hides the fallback as well.
        await api.CreateClient().PostAsJsonAsync($"/api/memes/{meme.Id}/takedown", new ReportMemeRequest(TakedownReason.Copyright, null, null), GameClient.Json);
        Assert.Equal(HttpStatusCode.NotFound, (await api.CreateClient().GetAsync(fallback.ImageUrl)).StatusCode);
    }

    [Fact]
    public async Task Without_an_image_model_the_caption_goes_on_a_plain_background()
    {
        var (curator, meme) = await ReviewableMemeAsync();
        api.Cards.Reply = _ => Brief;
        api.Images.Failure = new AiFeatureUnavailableException(AiFeature.Illustration);

        var fallback = await GameClient.ReadAsync<FallbackIllustrationDto>(await CreateAsync(curator, meme.Id, caption: "Pünktlich wie die Bahn"));

        Assert.False(fallback.Generated);
        Assert.Equal("Pünktlich wie die Bahn", fallback.Caption);
        Assert.Contains("NotConfigured", fallback.Summary, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_brief_that_names_the_source_is_never_drawn()
    {
        var (curator, meme) = await ReviewableMemeAsync();
        api.Cards.Reply = _ => """{"scene":"Loriot at breakfast, tapping a boiled egg.","caption":"Das Ei ist hart"}""";

        var fallback = await GameClient.ReadAsync<FallbackIllustrationDto>(await CreateAsync(curator, meme.Id));

        Assert.False(fallback.Generated);
        Assert.Empty(api.Images.Prompts);
        Assert.Contains("failed validation", fallback.Summary, StringComparison.Ordinal);
        Assert.Contains("must not name 'Loriot'", string.Join('\n', api.Cards.Calls.Last().Select(m => m.Text)), StringComparison.Ordinal); // the repair round said why
    }

    [Fact]
    public async Task The_fallback_can_only_be_chosen_once_it_exists()
    {
        var (curator, meme) = await ReviewableMemeAsync();

        var response = await curator.PutAsJsonAsync($"/api/curator/memes/{meme.Id}/draft",
            new EditDraftRequest(meme.Card!, meme.DraftTasks!, meme.Version, UseFallbackIllustration: true), GameClient.Json);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
