namespace MemeUp.AI.Budget;

/// <summary>
/// <c>AI:Budget</c>: spending limits enforced before any model call (PRD: about $20 per month).
/// <code>
/// "Budget": { "Enabled": true, "DailyUsdTotal": 0.70, "DefaultDailyUsdPerFeature": 0.25,
///             "DailyUsd": { "Tutor": 0.30 } }
/// </code>
/// Each call reserves its upper cost estimate, so parallel calls in one process cannot together pass a cap. The
/// Api and the Worker each see only their own reservations, and one call may cross a cap by its own cost.
/// </summary>
public sealed class AiBudgetOptions
{
    public const string SectionName = "AI:Budget";

    /// <summary>Kill switch: false stops every model call immediately.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Cap across all features per UTC day (default ≈ $20/month, see PRD); null means no total cap.</summary>
    public decimal? DailyUsdTotal { get; set; } = 0.70m;

    public decimal DefaultDailyUsdPerFeature { get; set; } = 0.25m;

    public Dictionary<AiFeature, decimal> DailyUsd { get; init; } = [];

    /// <summary>Output token limit sent with chat calls that set none; it bounds their cost estimate.</summary>
    public int MaxOutputTokens { get; set; } = 8192;

    public decimal CapFor(AiFeature feature) => DailyUsd.TryGetValue(feature, out var cap) ? cap : DefaultDailyUsdPerFeature;
}

/// <summary>
/// <c>AI:Pricing:Models:&lt;model id&gt;</c>: list prices in USD per million tokens, or per image. A model without
/// its price is not called; a free (e.g. local) model needs an explicit 0.
/// </summary>
public sealed class ModelPrice
{
    public decimal? InputPerMillion { get; set; }

    public decimal? OutputPerMillion { get; set; }

    /// <summary>Image models: price of one generated image.</summary>
    public decimal? PerImage { get; set; }
}

public sealed class AiPricingOptions
{
    public const string SectionName = "AI:Pricing";

    public Dictionary<string, ModelPrice> Models { get; init; } = new(StringComparer.OrdinalIgnoreCase);

    /// <returns>Cost in USD, or null when the model lacks an input or output price.</returns>
    public decimal? CostOf(string? model, long inputTokens, long outputTokens) =>
        model is not null && Models.TryGetValue(model, out var price)
            ? ((inputTokens * price.InputPerMillion) + (outputTokens * price.OutputPerMillion)) / 1_000_000m
            : null;

    /// <returns>Cost in USD of <paramref name="images"/> generated images, or null when the model has no price.</returns>
    public decimal? CostOfImages(string? model, int images) =>
        model is not null && Models.TryGetValue(model, out var price) ? images * price.PerImage : null;
}
