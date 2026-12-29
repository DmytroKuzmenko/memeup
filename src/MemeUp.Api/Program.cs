using System.Text.Json.Serialization;
using MemeUp.Api.Features.Auth;
using MemeUp.Api.Features.Curator;
using MemeUp.Api.Features.Game;
using MemeUp.Api.Features.System;
using MemeUp.Api.Features.Takedown;
using MemeUp.Api.Infrastructure;
using MemeUp.AI.Routing;
using MemeUp.Core.Persistence;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.AddMemeUpDatabase();
builder.AddMemeUpAI();

builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<AiUnavailableExceptionHandler>();
builder.Services.ConfigureHttpJsonOptions(o =>
{
    o.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
    o.SerializerOptions.NumberHandling = JsonNumberHandling.Strict; // numbers are numbers, in requests and in the contract
});

builder.Services.AddAuth(builder.Configuration);
builder.Services.AddGame(builder.Configuration);
builder.Services.AddCurator(builder.Configuration);
builder.Services.AddLegal(builder.Configuration);

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseMedia();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

var api = app.MapGroup("/api");
api.MapSystemEndpoints();
api.MapLegalEndpoints();
api.MapAuthEndpoints();
api.MapGameEndpoints();
api.MapCuratorEndpoints();
api.MapTakedownEndpoints();

app.MapDefaultEndpoints();

app.Run();

/// <summary>Entry point marker for integration tests.</summary>
public partial class Program;
