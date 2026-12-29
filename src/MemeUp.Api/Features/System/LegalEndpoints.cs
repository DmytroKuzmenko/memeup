using MemeUp.AI;
using MemeUp.AI.Routing;
using MemeUp.AI.Telemetry;
using Microsoft.Extensions.Options;

namespace MemeUp.Api.Features.System;

/// <summary>
/// <c>Legal</c> section: who runs this installation, shown on the legal pages. Kept out of the repository
/// (<c>Legal__OperatorName</c> and so on in the environment); whatever is not set is left out of the pages.
/// </summary>
public sealed class LegalOptions
{
    public const string SectionName = "Legal";

    public string? OperatorName { get; set; }
    public string? Email { get; set; }

    /// <summary>Postal address in one line.</summary>
    public string? Address { get; set; }

    /// <summary>Company that hosts the server.</summary>
    public string? HostingProvider { get; set; }
}

/// <param name="AnswerGradingHosts">Hosts that receive free answers; empty while AI grading is not configured.</param>
/// <param name="TracingHost">Langfuse host that receives technical data about AI calls; null when it is off.</param>
public sealed record LegalInfo(
    string? OperatorName, string? Email, string? Address, string? HostingProvider,
    IReadOnlyList<string> AnswerGradingHosts, string? TracingHost);

public static class LegalEndpoints
{
    public static IServiceCollection AddLegal(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<LegalOptions>(configuration.GetSection(LegalOptions.SectionName));
        services.Configure<LangfuseOptions>(configuration.GetSection(LangfuseOptions.SectionName));
        return services;
    }

    public static RouteGroupBuilder MapLegalEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/legal", (IOptions<LegalOptions> legal, IOptions<AiOptions> ai, IOptions<LangfuseOptions> langfuse) =>
                new LegalInfo(
                    Clean(legal.Value.OperatorName), Clean(legal.Value.Email), Clean(legal.Value.Address), Clean(legal.Value.HostingProvider),
                    AnswerGradingHosts(ai.Value),
                    langfuse.Value.Enabled ? langfuse.Value.BaseUrl.Host : null))
            .WithName("GetLegalInfo")
            .WithTags("System");

        return api;
    }

    /// <summary>Read from the AI routing itself, so the privacy page cannot disagree with where answers really go.</summary>
    private static string[] AnswerGradingHosts(AiOptions ai)
    {
        if (!ai.Features.TryGetValue(AiFeature.AnswerGrading, out var route))
        {
            return [];
        }

        return [.. new[] { route.Provider, route.Fallback?.Provider }
            .Select(name => name is null ? null : ai.Providers.GetValueOrDefault(name)?.Endpoint?.Host)
            .OfType<string>()
            .Distinct()];
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
