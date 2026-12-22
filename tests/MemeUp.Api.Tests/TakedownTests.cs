using System.Net;
using System.Net.Http.Json;
using MemeUp.Api.Features.Curator;
using MemeUp.Api.Features.Game;
using MemeUp.Api.Features.Takedown;
using MemeUp.Api.Tests.Infrastructure;
using MemeUp.Core.Content;
using MemeUp.Core.Memes;
using Microsoft.EntityFrameworkCore;

namespace MemeUp.Api.Tests;

[Collection(ApiTestGroup.Name)]
public sealed class TakedownTests(ApiFactory api)
{
    /// <summary>A Meme approved into its own published Level, as learners see it.</summary>
    private async Task<(HttpClient Curator, MemeDetailDto Meme, Guid LevelId)> PlayableMemeAsync()
    {
        api.Analysis.Reset();
        api.Cards.Reset();
        api.Tasks.Reset();
        api.Critic.Reset();
        var curator = await api.SignInAsCuratorAsync();
        var image = await GameClient.ReadAsync<MediaDto>(await CuratorTests.Upload(curator, TestImages.UniquePng(), "m.png"));
        var submitted = await GameClient.ReadAsync<MemeSummaryDto>(await curator.PostAsJsonAsync(
            "/api/curator/memes", new SubmitMemeRequest("https://example.de/meme", image.Url, "Bahn meme"), GameClient.Json));
        await api.DrainPipelineAsync();
        var meme = await GameClient.ReadAsync<MemeDetailDto>(await curator.GetAsync($"/api/curator/memes/{submitted.Id}"));

        var theme = await GameClient.ReadAsync<ThemeDto>(await curator.PostAsJsonAsync("/api/curator/themes", new ThemeRequest("Bahn", null, PublishStatus.Published), GameClient.Json));
        var level = await GameClient.ReadAsync<LevelDto>(await curator.PostAsJsonAsync($"/api/curator/themes/{theme.Id}/levels", new LevelRequest("Pünktlich", null, null, null, PublishStatus.Draft), GameClient.Json));
        await GameClient.ReadAsync<ApprovedMemeDto>(await curator.PostAsJsonAsync($"/api/curator/memes/{meme.Id}/approve",
            new ApproveMemeRequest(level.Id, [0], Publish: true, meme.Version), GameClient.Json));
        await GameClient.ReadAsync<LevelDto>(await curator.PutAsJsonAsync($"/api/curator/levels/{level.Id}",
            new LevelRequest("Pünktlich", null, null, null, PublishStatus.Published, level.Version), GameClient.Json));

        return (curator, await GameClient.ReadAsync<MemeDetailDto>(await curator.GetAsync($"/api/curator/memes/{meme.Id}")), level.Id);
    }

    private static Task<HttpResponseMessage> ReportAsync(HttpClient client, Guid memeId, string? contact = "rights@example.de") =>
        client.PostAsJsonAsync($"/api/memes/{memeId}/takedown",
            new ReportMemeRequest(TakedownReason.Copyright, "Das ist mein Foto.", contact), GameClient.Json);

    [Fact]
    public async Task A_report_hides_the_meme_and_its_image_at_once_and_reaches_the_curator()
    {
        var (curator, meme, levelId) = await PlayableMemeAsync();
        var anonymous = api.CreateClient();
        Assert.Equal(HttpStatusCode.OK, (await anonymous.GetAsync(meme.ImageUrl)).StatusCode);

        var reported = await ReportAsync(anonymous, meme.Id);

        Assert.Equal(HttpStatusCode.Accepted, reported.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await anonymous.GetAsync(meme.ImageUrl)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await anonymous.GetAsync(meme.OriginalImageUrl)).StatusCode);

        var (learner, _) = await api.SignInAsGuestAsync();
        Assert.Equal(HttpStatusCode.Conflict, (await learner.StartAsync(levelId)).StatusCode); // its only Task is gone from the Level

        var open = await GameClient.ReadAsync<List<TakedownDto>>(await curator.GetAsync("/api/curator/takedowns"));
        var request = Assert.Single(open, r => r.MemeId == meme.Id);
        Assert.Equal((TakedownReason.Copyright, "Das ist mein Foto.", "rights@example.de", true),
            (request.Reason, request.Message, request.Contact, request.MemeHidden));

        // Curators still see the image, through the authenticated API.
        var image = await curator.GetAsync($"/api/curator/memes/{meme.Id}/image");
        Assert.Equal(("image/webp", "no-store"), (image.Content.Headers.ContentType!.MediaType, image.Headers.CacheControl!.ToString()));
    }

    [Fact]
    public async Task Restoring_shows_the_meme_again_and_forgets_the_reporter_contact()
    {
        var (curator, meme, levelId) = await PlayableMemeAsync();
        var anonymous = api.CreateClient();
        await ReportAsync(anonymous, meme.Id);
        var (learner, _) = await api.SignInAsGuestAsync();
        await ReportAsync(learner.Http, meme.Id, contact: null); // a second report, signed in

        var resolved = await GameClient.ReadAsync<ResolvedTakedownDto>(await curator.PostAsJsonAsync(
            $"/api/curator/memes/{meme.Id}/takedown/resolve", new ResolveTakedownRequest(TakedownDecision.Restore, "Eigenes Foto der Redaktion"), GameClient.Json));

        Assert.Equal(2, resolved.ResolvedRequests);
        Assert.Equal(HttpStatusCode.OK, (await anonymous.GetAsync(meme.ImageUrl)).StatusCode);
        Assert.Equal(meme.ImageUrl, (await learner.StartOkAsync(levelId)).Task!.ImageUrl);
        var requests = await api.QueryAsync(db => db.TakedownRequests.Where(r => r.MemeId == meme.Id).ToListAsync());
        Assert.All(requests, r => Assert.Equal((TakedownStatus.Restored, (string?)null, "Eigenes Foto der Redaktion"), (r.Status, r.Contact, r.ResolutionNote)));
        Assert.Single(requests, r => r.ReporterId is not null);

        var again = await curator.PostAsJsonAsync($"/api/curator/memes/{meme.Id}/takedown/resolve", new ResolveTakedownRequest(TakedownDecision.Remove, null), GameClient.Json);
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
    }

    [Fact]
    public async Task Removing_takes_the_meme_down_for_good_and_deletes_its_images()
    {
        var (curator, meme, _) = await PlayableMemeAsync();
        await ReportAsync(api.CreateClient(), meme.Id);

        await curator.PostAsJsonAsync($"/api/curator/memes/{meme.Id}/takedown/resolve", new ResolveTakedownRequest(TakedownDecision.Remove, null), GameClient.Json);

        var removed = await GameClient.ReadAsync<MemeDetailDto>(await curator.GetAsync($"/api/curator/memes/{meme.Id}"));
        Assert.Equal(MemeStatus.Removed, removed.Status);
        Assert.False(File.Exists(Path.Combine(api.MediaRoot, Path.GetFileName(meme.ImageUrl!))));
        Assert.False(File.Exists(Path.Combine(api.MediaRoot, Path.GetFileName(meme.OriginalImageUrl!))));
        var tasks = await api.QueryAsync(db => db.Tasks.Where(t => t.MemeId == meme.Id).ToListAsync());
        Assert.All(tasks, t => Assert.Equal(PublishStatus.Draft, t.Status));
    }

    [Fact]
    public async Task Only_memes_learners_can_see_can_be_reported()
    {
        var curator = await api.SignInAsCuratorAsync();
        var image = await GameClient.ReadAsync<MediaDto>(await CuratorTests.Upload(curator, TestImages.TinyPng, "draft.png"));
        var inReview = await GameClient.ReadAsync<MemeSummaryDto>(await curator.PostAsJsonAsync(
            "/api/curator/memes", new SubmitMemeRequest(null, image.Url, null), GameClient.Json));

        Assert.Equal(HttpStatusCode.NotFound, (await ReportAsync(api.CreateClient(), inReview.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await ReportAsync(api.CreateClient(), Guid.NewGuid())).StatusCode);
        var tooLong = await api.CreateClient().PostAsJsonAsync($"/api/memes/{inReview.Id}/takedown",
            new ReportMemeRequest(TakedownReason.Other, new string('x', 1001), null), GameClient.Json);
        Assert.Equal(HttpStatusCode.BadRequest, tooLong.StatusCode);
    }
}
