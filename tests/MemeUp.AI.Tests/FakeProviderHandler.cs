using System.Net;
using System.Text;
using System.Text.Json.Nodes;

namespace MemeUp.AI.Tests;

/// <summary>
/// Answers like an OpenAI-compatible endpoint and records what was sent. <see cref="Script"/> can make the n-th
/// request (0-based) fail with a status code; <see cref="Delay"/> simulates a slow model.
/// </summary>
public sealed class FakeProviderHandler(string reply = "Hallo") : HttpMessageHandler
{
    public List<(Uri Uri, string? Authorization, JsonNode Body)> Requests { get; } = [];

    /// <summary>Status to return for a given request index; null means a normal answer.</summary>
    public Func<int, HttpStatusCode?> Script { get; set; } = _ => null;

    public TimeSpan Delay { get; set; } = TimeSpan.Zero;

    /// <summary>Model name in chat answers; null echoes the requested one. Providers often add a date to it.</summary>
    public string? AnswerModel { get; set; }

    /// <summary>False drops the token counts from chat answers.</summary>
    public bool ReportUsage { get; set; } = true;

    /// <summary>What <c>/images/generations</c> returns: a valid 1×1 PNG.</summary>
    public static readonly byte[] TinyPng = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==");

    /// <summary>Reply text for a given request index; null falls back to the constructor's reply.</summary>
    public Func<int, string?> ReplyFor { get; set; } = _ => null;

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = JsonNode.Parse(await request.Content!.ReadAsStringAsync(cancellationToken))!;
        int index;
        lock (Requests) // parallel calls share the handler
        {
            index = Requests.Count;
            Requests.Add((request.RequestUri!, request.Headers.Authorization?.ToString(), body));
        }

        if (Delay > TimeSpan.Zero)
        {
            await Task.Delay(Delay, cancellationToken);
        }

        if (Script(index) is { } status)
        {
            return new HttpResponseMessage(status) { Content = new StringContent("{\"error\":{\"message\":\"scripted\"}}", Encoding.UTF8, "application/json") };
        }

        if (request.RequestUri!.AbsolutePath.EndsWith("/images/generations", StringComparison.Ordinal))
        {
            var images = new JsonObject
            {
                ["created"] = 1_700_000_000,
                ["data"] = new JsonArray(new JsonObject { ["b64_json"] = Convert.ToBase64String(TinyPng) }),
            };
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(images.ToJsonString(), Encoding.UTF8, "application/json") };
        }

        if (body["stream"]?.GetValue<bool>() == true)
        {
            var chunk = new JsonObject
            {
                ["id"] = "chatcmpl-1",
                ["object"] = "chat.completion.chunk",
                ["created"] = 1_700_000_000,
                ["model"] = body["model"]!.GetValue<string>(),
                ["choices"] = new JsonArray(new JsonObject
                {
                    ["index"] = 0,
                    ["delta"] = new JsonObject { ["role"] = "assistant", ["content"] = reply },
                    ["finish_reason"] = "stop",
                }),
            };
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent($"data: {chunk.ToJsonString()}\n\ndata: [DONE]\n\n", Encoding.UTF8, "text/event-stream"),
            };
        }

        var response = new JsonObject
        {
            ["id"] = "chatcmpl-1",
            ["object"] = "chat.completion",
            ["created"] = 1_700_000_000,
            ["model"] = AnswerModel ?? body["model"]!.GetValue<string>(),
            ["choices"] = new JsonArray(new JsonObject
            {
                ["index"] = 0,
                ["message"] = new JsonObject { ["role"] = "assistant", ["content"] = ReplyFor(index) ?? reply },
                ["finish_reason"] = "stop",
            }),
            ["usage"] = new JsonObject { ["prompt_tokens"] = 12, ["completion_tokens"] = 3, ["total_tokens"] = 15 },
        };

        if (!ReportUsage)
        {
            response.Remove("usage");
        }

        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(response.ToJsonString(), Encoding.UTF8, "application/json"),
        };
    }
}
