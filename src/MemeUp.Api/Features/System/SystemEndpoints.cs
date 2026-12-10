using System.Reflection;

namespace MemeUp.Api.Features.System;

public static class SystemEndpoints
{
    public static RouteGroupBuilder MapSystemEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/info", (IHostEnvironment env) => new AppInfo(
                Name: "MemeUp",
                Version: Assembly.GetExecutingAssembly()
                    .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "unknown",
                Environment: env.EnvironmentName))
            .WithName("GetInfo")
            .WithTags("System");

        return api;
    }
}

public sealed record AppInfo(string Name, string Version, string Environment);
