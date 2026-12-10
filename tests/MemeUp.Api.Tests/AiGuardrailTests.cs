using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using MemeUp.AI;
using MemeUp.AI.Routing;
using MemeUp.Api.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace MemeUp.Api.Tests;

/// <summary>
/// The API-side guardrails for model-backed endpoints, on a minimal app with the same registrations, so they are
/// tested before the endpoints that use them (Tutor, grading, Sandbox) exist.
/// </summary>
public sealed class AiGuardrailTests
{
    private static async Task<WebApplication> StartAsync(Dictionary<string, string?>? settings = null)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Configuration.AddInMemoryCollection(settings ?? []);
        builder.Services.AddProblemDetails();
        builder.Services.AddExceptionHandler<AiUnavailableExceptionHandler>();
        builder.Services.AddRateLimiter(o =>
        {
            o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            o.AddAiPolicies(builder.Configuration);
        });

        var app = builder.Build();
        app.UseExceptionHandler();
        // Stand-in for JWT auth: the test picks the caller with headers.
        app.Use((http, next) =>
        {
            if (http.Request.Headers.TryGetValue("X-Sub", out var sub))
            {
                http.User = new ClaimsPrincipal(new ClaimsIdentity(
                    [new Claim("sub", sub.ToString()), new Claim("is_guest", http.Request.Headers["X-Guest"].ToString())], "test"));
            }

            return next(http);
        });
        app.UseRateLimiter();

        app.MapGet("/budget-spent", () => { throw new AiFeatureUnavailableException(AiFeature.Tutor, AiUnavailableReason.BudgetExhausted); });
        app.MapGet("/tutor", () => "ok").RequireRateLimiting(AiRateLimits.Learner);
        app.MapGet("/sandbox", () => "ok").RequireRateLimiting(AiRateLimits.Sandbox);

        await app.StartAsync();
        return app;
    }

    private static async Task<List<HttpStatusCode>> HitAsync(HttpClient client, string path, int times, Action<HttpRequestMessage>? setup = null)
    {
        var codes = new List<HttpStatusCode>();
        for (var i = 0; i < times; i++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, path);
            setup?.Invoke(request);
            codes.Add((await client.SendAsync(request)).StatusCode);
        }

        return codes;
    }

    [Fact]
    public async Task Unavailable_AI_becomes_a_503_problem_with_the_reason()
    {
        await using var app = await StartAsync();

        var response = await app.GetTestClient().GetAsync("/budget-spent");
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("https://memeup.de/problems/ai-unavailable", problem!.Type);
        Assert.Equal("BudgetExhausted", problem.Extensions["reason"]!.ToString());
        Assert.NotNull(response.Headers.RetryAfter);
    }

    [Fact]
    public async Task Guests_get_a_smaller_AI_allowance_than_registered_learners()
    {
        await using var app = await StartAsync(new() { ["RateLimiting:AiLearnerPerMinute"] = "3", ["RateLimiting:AiGuestPerMinute"] = "1" });
        var client = app.GetTestClient();

        var guest = await HitAsync(client, "/tutor", 2, r => { r.Headers.Add("X-Sub", "g1"); r.Headers.Add("X-Guest", "true"); });
        var learner = await HitAsync(client, "/tutor", 4, r => { r.Headers.Add("X-Sub", "l1"); r.Headers.Add("X-Guest", "false"); });

        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.TooManyRequests], guest);
        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.OK, HttpStatusCode.OK, HttpStatusCode.TooManyRequests], learner);
    }

    [Fact]
    public async Task Learners_do_not_share_an_allowance()
    {
        await using var app = await StartAsync(new() { ["RateLimiting:AiLearnerPerMinute"] = "1" });
        var client = app.GetTestClient();

        var a = await HitAsync(client, "/tutor", 1, r => r.Headers.Add("X-Sub", "a"));
        var b = await HitAsync(client, "/tutor", 1, r => r.Headers.Add("X-Sub", "b"));

        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.OK], [.. a, .. b]);
    }

    [Fact]
    public async Task The_sandbox_is_limited_per_visitor_ip()
    {
        await using var app = await StartAsync(new() { ["RateLimiting:AiSandboxPerHour"] = "2" });
        var client = app.GetTestClient();

        var one = await HitAsync(client, "/sandbox", 3, r => r.Headers.Add("CF-Connecting-IP", "203.0.113.1"));
        var other = await HitAsync(client, "/sandbox", 1, r => r.Headers.Add("CF-Connecting-IP", "203.0.113.2"));

        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.OK, HttpStatusCode.TooManyRequests], one);
        Assert.Equal([HttpStatusCode.OK], other);
    }
}
