using System.Reflection;

namespace MemeUp.Api.Infrastructure;

public static class BuildTime
{
    /// <summary>
    /// True when the app is loaded by the build-time OpenAPI generator rather than run as a server.
    /// Start-up checks that need production secrets (e.g. the JWT key) are skipped then.
    /// </summary>
    public static bool IsOpenApiGeneration { get; } =
        Assembly.GetEntryAssembly()?.GetName().Name == "GetDocument.Insider";
}
