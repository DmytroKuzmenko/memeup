using MemeUp.Api.Infrastructure;

namespace MemeUp.Api.Features.Game;

public static class GameEndpoints
{
    public static IServiceCollection AddGame(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<GameOptions>().Bind(configuration.GetSection(GameOptions.SectionName));
        services.AddScoped<LevelRunner>();
        services.AddScoped<Core.Grading.AnswerGrader>();
        services.AddSingleton<AiLearnerQuota>();
        return services;
    }

    public static RouteGroupBuilder MapGameEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);

        var game = api.MapGroup("/game")
            .RequireAuthorization()
            .AddEndpointFilter<NoStoreFilter>()
            .WithTags("Game");

        game.MapGet("/themes", ThemeQueries.GetThemes).WithName("GetThemes");
        game.MapGet("/themes/{themeId:guid}/levels", ThemeQueries.GetLevels).WithName("GetThemeLevels");

        game.MapGet("/levels/{levelId:guid}/intro", LevelEndpoints.Intro).WithName("GetLevelIntro");
        game.MapPost("/levels/{levelId:guid}/start", LevelEndpoints.Start).WithName("StartLevel");
        game.MapGet("/levels/{levelId:guid}/next", LevelEndpoints.Next).WithName("GetNextTask");
        game.MapPost("/levels/{levelId:guid}/replay", LevelEndpoints.Replay).WithName("ReplayLevel");

        game.MapPost("/tasks/{taskId:guid}/submit", SubmitAnswerEndpoint.Submit).WithName("SubmitAnswer");
        game.MapGet("/tasks/{taskId:guid}/explanation", ExplanationEndpoint.Get).WithName("GetTaskExplanation");

        game.MapGet("/leaderboard", Leaderboard.Get).WithName("GetLeaderboard");

        return api;
    }
}
