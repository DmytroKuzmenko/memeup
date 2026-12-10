using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using MemeUp.Api.Features.Game;
using MemeUp.Core.Content;

namespace MemeUp.Api.Tests.Infrastructure;

/// <summary>Thin typed wrapper over the game endpoints for readable tests.</summary>
public sealed class GameClient(HttpClient http)
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    public HttpClient Http => http;

    public Task<HttpResponseMessage> StartAsync(Guid levelId) => http.PostAsync($"/api/game/levels/{levelId}/start", null);

    public Task<HttpResponseMessage> NextAsync(Guid levelId) => http.GetAsync($"/api/game/levels/{levelId}/next");

    public Task<HttpResponseMessage> ReplayAsync(Guid levelId) => http.PostAsync($"/api/game/levels/{levelId}/replay", null);

    public Task<HttpResponseMessage> SubmitAsync(Guid taskId, SubmitAnswerRequest request) =>
        http.PostAsJsonAsync($"/api/game/tasks/{taskId}/submit", request, Json);

    public async Task<TaskDelivery> StartOkAsync(Guid levelId) => await ReadAsync<TaskDelivery>(await StartAsync(levelId));

    public async Task<SubmitAnswerResponse> SubmitOkAsync(Guid taskId, SubmitAnswerRequest request) =>
        await ReadAsync<SubmitAnswerResponse>(await SubmitAsync(taskId, request));

    public async Task<List<LevelSummary>> LevelsAsync(Guid themeId) =>
        await ReadAsync<List<LevelSummary>>(await http.GetAsync($"/api/game/themes/{themeId}/levels"));

    /// <summary>Answers the delivered Task correctly using the seeded content.</summary>
    public Task<SubmitAnswerResponse> AnswerCorrectlyAsync(GameTask delivered, TaskItem seeded) =>
        SubmitOkAsync(delivered.Id, CorrectAnswer(delivered, seeded));

    public static SubmitAnswerRequest CorrectAnswer(GameTask delivered, TaskItem seeded) =>
        seeded.Type.RequiresTextAnswer()
            ? new(delivered.AttemptToken, null, [.. seeded.Options.Select(o => new TextAnswerDto(o.Id, o.CorrectAnswer))])
            : new(delivered.AttemptToken, [.. seeded.Options.Where(o => o.IsCorrect).Select(o => o.Id)], null);

    public static SubmitAnswerRequest WrongChoice(GameTask delivered, TaskItem seeded) =>
        new(delivered.AttemptToken, [seeded.Options.First(o => !o.IsCorrect).Id], null);

    public static async Task<T> ReadAsync<T>(HttpResponseMessage response)
    {
        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException(
                $"{(int)response.StatusCode} {response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        }

        return (await response.Content.ReadFromJsonAsync<T>(Json))!;
    }
}
