using System.Net;
using System.Net.Http.Json;
using MemeUp.Api.Features.Curator;
using MemeUp.Api.Features.Game;
using MemeUp.Api.Tests.Infrastructure;
using MemeUp.Core.Content;
using MemeUp.Core.Memes;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MemeUp.Api.Tests;

[Collection(ApiTestGroup.Name)]
public sealed class ReviewTests(ApiFactory api)
{
    private async Task<(HttpClient Curator, MemeDetailDto Meme)> ReviewableMemeAsync(string? sourceUrl = "https://example.de/meme")
    {
        api.Analysis.Reset();
        api.Cards.Reset();
        api.Tasks.Reset();
        api.Critic.Reset();
        var curator = await api.SignInAsCuratorAsync();
        var image = await GameClient.ReadAsync<MediaDto>(await CuratorTests.Upload(curator, TestImages.TinyPng, "m.png"));
        var submitted = await GameClient.ReadAsync<MemeSummaryDto>(await curator.PostAsJsonAsync(
            "/api/curator/memes", new SubmitMemeRequest(sourceUrl, image.Url, "Bahn meme"), GameClient.Json));
        await api.DrainPipelineAsync();
        var meme = await GameClient.ReadAsync<MemeDetailDto>(await curator.GetAsync($"/api/curator/memes/{submitted.Id}"));
        Assert.Equal(MemeStatus.ReadyForReview, meme.Status);
        return (curator, meme);
    }

    private static async Task<LevelDto> NewLevelAsync(HttpClient curator)
    {
        var theme = await GameClient.ReadAsync<ThemeDto>(await curator.PostAsJsonAsync("/api/curator/themes", new ThemeRequest("Bahn", null, PublishStatus.Published), GameClient.Json));
        return await GameClient.ReadAsync<LevelDto>(await curator.PostAsJsonAsync($"/api/curator/themes/{theme.Id}/levels", new LevelRequest("Pünktlich", null, null, null, PublishStatus.Draft), GameClient.Json));
    }

    [Fact]
    public async Task A_curator_corrects_the_card_and_the_edit_is_kept_for_the_Golden_Set()
    {
        var (curator, meme) = await ReviewableMemeAsync();
        var corrected = meme.Card! with { CefrLevel = "B2", GrammarFocus = "Konjunktiv" };

        var response = await curator.PutAsJsonAsync($"/api/curator/memes/{meme.Id}/draft",
            new EditDraftRequest(corrected, meme.DraftTasks!, meme.Version), GameClient.Json);
        var saved = await GameClient.ReadAsync<MemeDetailDto>(response);

        Assert.Equal(("B2", "Konjunktiv"), (saved.Card!.CefrLevel, saved.Card.GrammarFocus));
        var edit = await api.QueryAsync(db => db.MemeEdits.SingleAsync(e => e.MemeId == meme.Id));
        Assert.Contains("\"cefrLevel\": \"B1\"", edit.BeforeJson.Replace("\":\"", "\": \"", StringComparison.Ordinal), StringComparison.Ordinal);
        Assert.Contains("Konjunktiv", edit.AfterJson, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Curator_edits_meet_the_same_validation_as_model_output()
    {
        var (curator, meme) = await ReviewableMemeAsync();
        var broken = meme.Card! with { CefrLevel = "Z9" };
        var twoCorrect = meme.DraftTasks![0] with { Options = [.. meme.DraftTasks[0].Options.Select(o => o with { IsCorrect = true })] };

        var response = await curator.PutAsJsonAsync($"/api/curator/memes/{meme.Id}/draft",
            new EditDraftRequest(broken, [twoCorrect], meme.Version), GameClient.Json);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains(problem!.Errors["card"], e => e.Contains("cefrLevel", StringComparison.Ordinal));
        Assert.Contains(problem.Errors["draftTasks"], e => e.Contains("exactly one option", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Stale_edits_are_rejected()
    {
        var (curator, meme) = await ReviewableMemeAsync();
        var first = await curator.PutAsJsonAsync($"/api/curator/memes/{meme.Id}/draft", new EditDraftRequest(meme.Card!, meme.DraftTasks!, meme.Version), GameClient.Json);
        Assert.True(first.IsSuccessStatusCode, await first.Content.ReadAsStringAsync());

        var edited = await GameClient.ReadAsync<MemeDetailDto>(first);
        Assert.NotEqual(meme.Version, edited.Version);

        var stale = await curator.PutAsJsonAsync($"/api/curator/memes/{meme.Id}/draft", new EditDraftRequest(meme.Card!, meme.DraftTasks!, meme.Version), GameClient.Json);

        Assert.True(stale.StatusCode == HttpStatusCode.Conflict,
            $"v0={meme.Version} v1={edited.Version} -> {stale.StatusCode}: {await stale.Content.ReadAsStringAsync()}");
    }

    [Fact]
    public async Task An_approved_meme_becomes_playable_tasks_with_its_image_and_source()
    {
        var (curator, meme) = await ReviewableMemeAsync();
        var level = await NewLevelAsync(curator);

        var approved = await GameClient.ReadAsync<ApprovedMemeDto>(await curator.PostAsJsonAsync($"/api/curator/memes/{meme.Id}/approve",
            new ApproveMemeRequest(level.Id, [0, 2], Publish: true, meme.Version), GameClient.Json));
        await curator.PutAsJsonAsync($"/api/curator/levels/{level.Id}", new LevelRequest("Pünktlich", null, null, null, PublishStatus.Published, level.Version), GameClient.Json);

        Assert.Equal(2, approved.TaskIds.Count);
        var tasks = await api.QueryAsync(db => db.Tasks.Where(t => t.LevelId == level.Id).OrderBy(t => t.OrderIndex).ToListAsync());
        Assert.All(tasks, t => Assert.Equal((meme.Id, meme.ImageUrl, "https://example.de/meme"), (t.MemeId!.Value, t.ImageUrl, t.ImageSourceUrl)));
        Assert.Equal([meme.DraftTasks![0].Type, meme.DraftTasks[2].Type], tasks.Select(t => t.Type));

        var (learner, _) = await api.SignInAsGuestAsync();
        var delivery = await learner.StartOkAsync(level.Id);
        Assert.Equal((meme.ImageUrl, meme.Id, "https://example.de/meme", "Bahn meme"),
            (delivery.Task!.ImageUrl, delivery.Task.MemeId, delivery.Task.ImageSourceUrl, delivery.Task.Attribution));
        Assert.Equal(MemeStatus.Approved, (await GameClient.ReadAsync<MemeDetailDto>(await curator.GetAsync($"/api/curator/memes/{meme.Id}"))).Status);
    }

    [Fact]
    public async Task A_meme_without_a_source_link_cannot_be_approved_until_the_curator_adds_one()
    {
        var (curator, meme) = await ReviewableMemeAsync(sourceUrl: null);
        var level = await NewLevelAsync(curator);

        var refused = await curator.PostAsJsonAsync($"/api/curator/memes/{meme.Id}/approve", new ApproveMemeRequest(level.Id, null, false, meme.Version), GameClient.Json);
        var problem = await refused.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        Assert.Equal(["Required"], problem!.Errors["sourceUrl"]);

        var badUrl = await curator.PutAsJsonAsync($"/api/curator/memes/{meme.Id}/draft",
            new EditDraftRequest(meme.Card!, meme.DraftTasks!, meme.Version, SourceUrl: "javascript:alert(1)"), GameClient.Json);
        Assert.Equal(HttpStatusCode.BadRequest, badUrl.StatusCode);

        var edited = await GameClient.ReadAsync<MemeDetailDto>(await curator.PutAsJsonAsync($"/api/curator/memes/{meme.Id}/draft",
            new EditDraftRequest(meme.Card!, meme.DraftTasks!, meme.Version, "https://www.reddit.com/r/de/comments/x", "r/de"), GameClient.Json));
        Assert.Equal(("https://www.reddit.com/r/de/comments/x", "r/de"), (edited.SourceUrl, edited.Attribution));

        var approved = await curator.PostAsJsonAsync($"/api/curator/memes/{meme.Id}/approve", new ApproveMemeRequest(level.Id, null, false, edited.Version), GameClient.Json);
        Assert.Equal(HttpStatusCode.OK, approved.StatusCode);
    }

    [Fact]
    public async Task A_meme_is_approved_or_rejected_once()
    {
        var (curator, meme) = await ReviewableMemeAsync();
        var level = await NewLevelAsync(curator);
        await curator.PostAsJsonAsync($"/api/curator/memes/{meme.Id}/approve", new ApproveMemeRequest(level.Id, null, false, meme.Version), GameClient.Json);
        var after = await GameClient.ReadAsync<MemeDetailDto>(await curator.GetAsync($"/api/curator/memes/{meme.Id}"));

        var again = await curator.PostAsJsonAsync($"/api/curator/memes/{meme.Id}/approve", new ApproveMemeRequest(level.Id, null, false, after.Version), GameClient.Json);
        var reject = await curator.PostAsJsonAsync($"/api/curator/memes/{meme.Id}/reject", new RejectMemeRequest("late", after.Version), GameClient.Json);

        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, reject.StatusCode);
    }

    [Fact]
    public async Task Rejection_records_the_reason()
    {
        var (curator, meme) = await ReviewableMemeAsync();

        var rejected = await GameClient.ReadAsync<MemeDetailDto>(await curator.PostAsJsonAsync($"/api/curator/memes/{meme.Id}/reject",
            new RejectMemeRequest("The joke only works with the video.", meme.Version), GameClient.Json));

        Assert.Equal((MemeStatus.Rejected, "The joke only works with the video."), (rejected.Status, rejected.ReviewNote));
    }
}
