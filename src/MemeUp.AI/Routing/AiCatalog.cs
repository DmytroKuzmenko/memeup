using Microsoft.Extensions.Options;

namespace MemeUp.AI.Routing;

/// <summary>Which provider and model serve each feature. Feeds the public AI Insights page.</summary>
public sealed record AiFeatureInfo(AiFeature Feature, bool Configured, string? Provider, string? Model);

public interface IAiCatalog
{
    IReadOnlyList<AiFeatureInfo> Features { get; }
}

internal sealed class AiCatalog(IOptions<AiOptions> options) : IAiCatalog
{
    public IReadOnlyList<AiFeatureInfo> Features { get; } =
        [.. Enum.GetValues<AiFeature>().Select(f => options.Value.Features.TryGetValue(f, out var route)
            ? new AiFeatureInfo(f, true, route.Provider, route.Model)
            : new AiFeatureInfo(f, false, null, null))];
}
