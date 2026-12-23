using System.Net;
using Microsoft.EntityFrameworkCore;
using MemeUp.Api.Features.Game;
using MemeUp.Api.Tests.Infrastructure;
using MemeUp.Core.Content;

namespace MemeUp.Api.Tests;

[Collection(ApiTestGroup.Name)]
public sealed class ExplanationLanguageTests(ApiFactory api)
{
    private async Task<SubmitAnswerResponse> AnswerAsync(ExplanationLanguage? language)
    {
        var (_, _, levelId) = await api.PlayableMemeAsync();
        var (learner, _) = await api.SignInAsGuestAsync();
        var delivered = await learner.StartOkAsync(levelId);
        var task = delivered.Task!;
        var correct = await api.QueryAsync(db => db.Tasks.Where(t => t.Id == task.Id).Select(t => t.Options.First(o => o.IsCorrect).Id).FirstAsync());

        return await learner.SubmitOkAsync(task.Id, new SubmitAnswerRequest(task.AttemptToken, [correct], null, language));
    }

    [Fact]
    public async Task Erklaer_es_auf_Deutsch_explains_the_task_and_the_meme_in_simple_German()
    {
        var result = await AnswerAsync(ExplanationLanguage.De);

        Assert.Equal("Züge sind selten pünktlich.", result.ExplanationText);
        Assert.Equal((ExplanationLanguage.De, "Die Bahn ist oft zu spät. Ein pünktlicher Zug ist eine Sensation."), (result.Meme!.Language, result.Meme.Humour));
    }

    [Fact]
    public async Task Ukrainian_learners_get_Ukrainian_explanations()
    {
        var result = await AnswerAsync(ExplanationLanguage.Uk);

        Assert.Equal("Потяги рідко приходять вчасно.", result.ExplanationText);
        Assert.Equal("Коли потяг приходить вчасно", result.Meme!.Translation);
    }

    [Fact]
    public async Task Without_a_language_the_explanation_is_English()
    {
        var result = await AnswerAsync(null);

        Assert.Equal("Trains are rarely on time.", result.ExplanationText);
        Assert.Equal("Delays are a national running joke.", result.Meme!.Kulturnotiz);
    }

    [Fact]
    public async Task A_settled_task_can_be_re_explained_in_German_but_an_open_one_gives_nothing_away()
    {
        var (_, _, levelId) = await api.PlayableMemeAsync();
        var (learner, _) = await api.SignInAsGuestAsync();
        var task = (await learner.StartOkAsync(levelId)).Task!;

        Assert.Equal(HttpStatusCode.NotFound, (await learner.Http.GetAsync($"/api/game/tasks/{task.Id}/explanation?language=De")).StatusCode);

        var correct = await api.QueryAsync(db => db.Tasks.Where(t => t.Id == task.Id).Select(t => t.Options.First(o => o.IsCorrect).Id).FirstAsync());
        await learner.SubmitOkAsync(task.Id, new SubmitAnswerRequest(task.AttemptToken, [correct], null, ExplanationLanguage.En));
        var german = await GameClient.ReadAsync<TaskExplanationDto>(await learner.Http.GetAsync($"/api/game/tasks/{task.Id}/explanation?language=De"));

        Assert.Equal(("Züge sind selten pünktlich.", "Wenn der Zug pünktlich kommt"), (german.ExplanationText, german.Meme!.Translation));
        var (stranger, _) = await api.SignInAsGuestAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.Http.GetAsync($"/api/game/tasks/{task.Id}/explanation?language=De")).StatusCode);
    }
}
