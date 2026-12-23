using MemeUp.Api.Features.Auth;
using MemeUp.Api.Infrastructure;
using MemeUp.Core.Memes.Pipeline;
using MemeUp.Core.Storage;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;

namespace MemeUp.Api.Features.Curator;

public static class CuratorEndpoints
{
    public static IServiceCollection AddCurator(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddMemoryCache(o => o.SizeLimit = 10_000);
        services.AddSingleton<HiddenMedia>();
        return services.AddMemePipeline(configuration); // media storage, image fetcher, pipeline dispatcher
    }

    public static RouteGroupBuilder MapCuratorEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);

        var curator = api.MapGroup("/curator")
            .RequireAuthorization(AuthRegistration.CuratorPolicy)
            .AddEndpointFilter<NoStoreFilter>()
            .WithTags("Curator");

        curator.MapGet("/themes", CuratorThemeEndpoints.List);
        curator.MapPost("/themes", CuratorThemeEndpoints.Create);
        curator.MapPut("/themes/order", CuratorThemeEndpoints.Reorder);
        curator.MapPut("/themes/{themeId:guid}", CuratorThemeEndpoints.Update);
        curator.MapDelete("/themes/{themeId:guid}", CuratorThemeEndpoints.Delete);

        curator.MapGet("/themes/{themeId:guid}/levels", CuratorLevelEndpoints.List);
        curator.MapPost("/themes/{themeId:guid}/levels", CuratorLevelEndpoints.Create);
        curator.MapPut("/themes/{themeId:guid}/levels/order", CuratorLevelEndpoints.Reorder);
        curator.MapPut("/levels/{levelId:guid}", CuratorLevelEndpoints.Update);
        curator.MapDelete("/levels/{levelId:guid}", CuratorLevelEndpoints.Delete);

        curator.MapGet("/levels/{levelId:guid}/tasks", CuratorTaskEndpoints.List);
        curator.MapPost("/levels/{levelId:guid}/tasks", CuratorTaskEndpoints.Create);
        curator.MapPut("/levels/{levelId:guid}/tasks/order", CuratorTaskEndpoints.Reorder);
        curator.MapGet("/tasks/{taskId:guid}", CuratorTaskEndpoints.Get);
        curator.MapPut("/tasks/{taskId:guid}", CuratorTaskEndpoints.Update);
        curator.MapDelete("/tasks/{taskId:guid}", CuratorTaskEndpoints.Delete);

        curator.MapGet("/memes", CuratorMemeEndpoints.List);
        curator.MapPost("/memes", CuratorMemeEndpoints.Submit);
        curator.MapGet("/memes/{memeId:guid}", CuratorMemeEndpoints.Get);
        curator.MapPost("/memes/{memeId:guid}/retry", CuratorMemeEndpoints.Retry);
        curator.MapPut("/memes/{memeId:guid}/draft", CuratorReviewEndpoints.EditDraft);
        curator.MapPost("/memes/{memeId:guid}/approve", CuratorReviewEndpoints.Approve);
        curator.MapPost("/memes/{memeId:guid}/reject", CuratorReviewEndpoints.Reject);
        curator.MapGet("/memes/{memeId:guid}/image", CuratorTakedownEndpoints.Image);
        curator.MapPost("/memes/{memeId:guid}/fallback", CuratorReviewEndpoints.CreateFallback);

        curator.MapGet("/takedowns", CuratorTakedownEndpoints.List);
        curator.MapPost("/memes/{memeId:guid}/takedown/resolve", CuratorTakedownEndpoints.Resolve);

        // Bearer-token API: no cookies, so antiforgery tokens add nothing here.
        curator.MapPost("/media", CuratorMediaEndpoints.Upload).DisableAntiforgery();

        return api;
    }

    /// <summary>
    /// Serves stored media, except images of hidden Memes. Files are content-addressed, but responses are cached for
    /// ten minutes only, not forever: a takedown has to reach browsers and the CDN within that time.
    /// </summary>
    public static IApplicationBuilder UseMedia(this IApplicationBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);

        var storage = app.ApplicationServices.GetRequiredService<LocalMediaStorage>();
        var options = app.ApplicationServices.GetRequiredService<IOptions<MediaOptions>>().Value;
        Directory.CreateDirectory(storage.RootPath);

        app.Use(async (context, next) =>
        {
            var path = context.Request.Path;
            if (path.StartsWithSegments(options.PublicPath)
                && await context.RequestServices.GetRequiredService<HiddenMedia>().IsHiddenAsync(path.Value!, context.RequestAborted))
            {
                context.Response.StatusCode = StatusCodes.Status404NotFound;
                context.Response.Headers[HeaderNames.CacheControl] = "no-store";
                return;
            }

            await next(context);
        });

        return app.UseStaticFiles(new StaticFileOptions
        {
            FileProvider = new PhysicalFileProvider(storage.RootPath),
            RequestPath = options.PublicPath,
            OnPrepareResponse = ctx =>
            {
                ctx.Context.Response.Headers[HeaderNames.CacheControl] = "public, max-age=600";
                ctx.Context.Response.Headers[HeaderNames.XContentTypeOptions] = "nosniff";
            },
        });
    }
}
