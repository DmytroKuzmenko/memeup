using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using MemeUp.Api.Features.Curator;
using MemeUp.Api.Features.Game;
using MemeUp.Api.Tests.Infrastructure;
using MemeUp.Core.Content;
using Microsoft.AspNetCore.Mvc;

namespace MemeUp.Api.Tests;

[Collection(ApiTestGroup.Name)]
public sealed class CuratorTests(ApiFactory api)
{
    private static readonly byte[] TinyPng = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==");

    private static TaskRequest ChoiceTask(PublishStatus status = PublishStatus.Published, uint version = 0) => new(
        TaskType.TextChoice, "Was bedeutet „Feierabend“?", null, "https://example.de/meme", "End of the working day.",
        null, 10, 5, 0, status,
        [new TaskOptionDto(null, "end of work", null, true, null), new TaskOptionDto(null, "party", null, false, null)],
        version);

    private static async Task<T> ReadAsync<T>(Task<HttpResponseMessage> response) => await GameClient.ReadAsync<T>(await response);

    private static async Task<string?> ProblemTypeAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<ProblemDetails>())?.Type?.Replace("https://memeup.de/problems/", "", StringComparison.Ordinal);

    private static Task<HttpResponseMessage> Post<T>(HttpClient c, string path, T body) => c.PostAsJsonAsync(path, body, GameClient.Json);

    private static Task<HttpResponseMessage> Put<T>(HttpClient c, string path, T body) => c.PutAsJsonAsync(path, body, GameClient.Json);

    [Fact]
    public async Task Curator_endpoints_reject_learners_and_anonymous_callers()
    {
        var (learner, _) = await api.SignInAsGuestAsync();

        Assert.Equal(HttpStatusCode.Forbidden, (await learner.Http.GetAsync("/api/curator/themes")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.CreateClient().GetAsync("/api/curator/themes")).StatusCode);
    }

    [Fact]
    public async Task Content_built_by_a_curator_becomes_playable_once_published()
    {
        var curator = await api.SignInAsCuratorAsync();
        var theme = await ReadAsync<ThemeDto>(Post(curator, "/api/curator/themes", new ThemeRequest("Feierabend", null, PublishStatus.Published)));
        var level = await ReadAsync<LevelDto>(Post(curator, $"/api/curator/themes/{theme.Id}/levels",
            new LevelRequest("Nach der Arbeit", null, null, 60, PublishStatus.Draft)));
        var task = await ReadAsync<TaskDto>(Post(curator, $"/api/curator/levels/{level.Id}/tasks", ChoiceTask()));

        var (learner, _) = await api.SignInAsGuestAsync();
        var hidden = await GameClient.ReadAsync<List<LevelSummary>>(await learner.Http.GetAsync($"/api/game/themes/{theme.Id}/levels"));
        Assert.Empty(hidden);

        await ReadAsync<LevelDto>(Put(curator, $"/api/curator/levels/{level.Id}",
            new LevelRequest("Nach der Arbeit", null, null, 60, PublishStatus.Published, level.Version)));

        var delivery = await learner.StartOkAsync(level.Id);
        Assert.Equal(task.Id, delivery.Task!.Id);
        Assert.DoesNotContain("correctAnswer", await (await learner.Http.GetAsync($"/api/game/levels/{level.Id}/next")).Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Invalid_tasks_are_rejected_with_field_errors()
    {
        var curator = await api.SignInAsCuratorAsync();
        var theme = await ReadAsync<ThemeDto>(Post(curator, "/api/curator/themes", new ThemeRequest("Bürokratie", null, PublishStatus.Draft)));
        var level = await ReadAsync<LevelDto>(Post(curator, $"/api/curator/themes/{theme.Id}/levels", new LevelRequest("Formulare", null, null, null, PublishStatus.Draft)));

        var noCorrectOption = ChoiceTask() with { Options = [new(null, "a", null, false, null), new(null, "b", null, false, null)] };
        var response = await Post(curator, $"/api/curator/levels/{level.Id}/tasks", noCorrectOption);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("AtLeastOneCorrect", problem!.Errors["options"]);
    }

    [Fact]
    public async Task Concurrent_edits_are_detected_by_version()
    {
        var curator = await api.SignInAsCuratorAsync();
        var theme = await ReadAsync<ThemeDto>(Post(curator, "/api/curator/themes", new ThemeRequest("Essen", null, PublishStatus.Draft)));

        var first = await Put(curator, $"/api/curator/themes/{theme.Id}", new ThemeRequest("Essen & Trinken", null, PublishStatus.Draft, theme.Version));
        var stale = await Put(curator, $"/api/curator/themes/{theme.Id}", new ThemeRequest("Essen und so", null, PublishStatus.Draft, theme.Version));

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        Assert.Equal("version-conflict", await ProblemTypeAsync(stale));
    }

    [Fact]
    public async Task Published_content_must_be_unpublished_before_deletion()
    {
        var curator = await api.SignInAsCuratorAsync();
        var theme = await ReadAsync<ThemeDto>(Post(curator, "/api/curator/themes", new ThemeRequest("Kehrwoche", null, PublishStatus.Published)));

        var refused = await curator.DeleteAsync($"/api/curator/themes/{theme.Id}");
        var draft = await ReadAsync<ThemeDto>(Put(curator, $"/api/curator/themes/{theme.Id}", new ThemeRequest("Kehrwoche", null, PublishStatus.Draft, theme.Version)));
        var deleted = await curator.DeleteAsync($"/api/curator/themes/{draft.Id}");

        Assert.Equal("unpublish-first", await ProblemTypeAsync(refused));
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
    }

    [Fact]
    public async Task A_published_level_keeps_at_least_one_published_task()
    {
        var curator = await api.SignInAsCuratorAsync();
        var theme = await ReadAsync<ThemeDto>(Post(curator, "/api/curator/themes", new ThemeRequest("Pfand", null, PublishStatus.Published)));
        var level = await ReadAsync<LevelDto>(Post(curator, $"/api/curator/themes/{theme.Id}/levels", new LevelRequest("Flaschen", null, null, null, PublishStatus.Draft)));

        var tooEarly = await Put(curator, $"/api/curator/levels/{level.Id}", new LevelRequest("Flaschen", null, null, null, PublishStatus.Published, level.Version));
        Assert.Equal("level-has-no-published-tasks", await ProblemTypeAsync(tooEarly));

        var task = await ReadAsync<TaskDto>(Post(curator, $"/api/curator/levels/{level.Id}/tasks", ChoiceTask()));
        await ReadAsync<LevelDto>(Put(curator, $"/api/curator/levels/{level.Id}", new LevelRequest("Flaschen", null, null, null, PublishStatus.Published, level.Version)));

        var unpublishLast = await Put(curator, $"/api/curator/tasks/{task.Id}", ChoiceTask(PublishStatus.Draft, task.Version));
        Assert.Equal("level-has-no-published-tasks", await ProblemTypeAsync(unpublishLast));
    }

    [Fact]
    public async Task Tasks_can_be_reordered()
    {
        var curator = await api.SignInAsCuratorAsync();
        var theme = await ReadAsync<ThemeDto>(Post(curator, "/api/curator/themes", new ThemeRequest("Dialekte", null, PublishStatus.Draft)));
        var level = await ReadAsync<LevelDto>(Post(curator, $"/api/curator/themes/{theme.Id}/levels", new LevelRequest("Bairisch", null, null, null, PublishStatus.Draft)));
        var a = await ReadAsync<TaskDto>(Post(curator, $"/api/curator/levels/{level.Id}/tasks", ChoiceTask()));
        var b = await ReadAsync<TaskDto>(Post(curator, $"/api/curator/levels/{level.Id}/tasks", ChoiceTask()));

        var partial = await Put(curator, $"/api/curator/levels/{level.Id}/tasks/order", new OrderRequest([b.Id]));
        var full = await Put(curator, $"/api/curator/levels/{level.Id}/tasks/order", new OrderRequest([b.Id, a.Id]));
        var tasks = await ReadAsync<List<TaskDto>>(curator.GetAsync($"/api/curator/levels/{level.Id}/tasks"));

        Assert.Equal(HttpStatusCode.BadRequest, partial.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, full.StatusCode);
        Assert.Equal([b.Id, a.Id], tasks.Select(t => t.Id));
    }

    [Fact]
    public async Task Uploaded_images_are_content_addressed_and_served_immutably()
    {
        var curator = await api.SignInAsCuratorAsync();

        var first = await ReadAsync<MediaDto>(Upload(curator, TinyPng, "meme.png"));
        var again = await ReadAsync<MediaDto>(Upload(curator, TinyPng, "renamed.jpg"));
        var served = await api.CreateClient().GetAsync(first.Url);

        Assert.Equal(first.Url, again.Url); // same bytes, same file
        Assert.Equal("image/png", first.ContentType);
        Assert.Equal(TinyPng, await served.Content.ReadAsByteArrayAsync());
        Assert.Contains("immutable", served.Headers.CacheControl!.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Non_images_are_rejected_whatever_their_name()
    {
        var curator = await api.SignInAsCuratorAsync();

        var response = await Upload(curator, "<script>alert(1)</script>"u8.ToArray(), "evil.png");

        Assert.Equal(HttpStatusCode.UnsupportedMediaType, response.StatusCode);
    }

    private static Task<HttpResponseMessage> Upload(HttpClient client, byte[] bytes, string fileName)
    {
        var content = new MultipartFormDataContent();
        var file = new ByteArrayContent(bytes);
        file.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        content.Add(file, "file", fileName);
        return client.PostAsync("/api/curator/media", content);
    }
}
