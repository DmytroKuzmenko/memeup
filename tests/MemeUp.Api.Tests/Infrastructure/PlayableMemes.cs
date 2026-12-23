using System.Net.Http.Json;
using MemeUp.Api.Features.Curator;
using MemeUp.Core.Content;

namespace MemeUp.Api.Tests.Infrastructure;

public static class PlayableMemes
{
    /// <summary>A Meme approved into its own published Level, as learners see it.</summary>
    public static async Task<(HttpClient Curator, MemeDetailDto Meme, Guid LevelId)> PlayableMemeAsync(this ApiFactory api, int taskIndex = 0)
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
            new ApproveMemeRequest(level.Id, [taskIndex], Publish: true, meme.Version), GameClient.Json));
        await GameClient.ReadAsync<LevelDto>(await curator.PutAsJsonAsync($"/api/curator/levels/{level.Id}",
            new LevelRequest("Pünktlich", null, null, null, PublishStatus.Published, level.Version), GameClient.Json));

        return (curator, await GameClient.ReadAsync<MemeDetailDto>(await curator.GetAsync($"/api/curator/memes/{meme.Id}")), level.Id);
    }
}
