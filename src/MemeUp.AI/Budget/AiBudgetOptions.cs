namespace MemeUp.AI.Budget;

/// <summary>
/// <c>AI:Budget</c>: spending limits enforced before any model call (PRD: about $20 per month).
/// <code>
/// "Budget": { "Enabled": true, "DailyUsdTotal": 0.70, "DefaultDailyUsdPerFeature": 0.25,
///             "DailyUsd": { "Tutor": 0.30 } }
/// </code>
/// Limits are soft under concurrency: requests already in flight when a cap is reached still finish.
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

    public decimal CapFor(AiFeature feature) => DailyUsd.TryGetValue(feature, out var cap) ? cap : DefaultDailyUsdPerFeature;
}

/// <summary><c>AI:Pricing:&lt;model id&gt;</c>: list prices in USD per million tokens.</summary>
public sealed class ModelPrice
{
    public decimal InputPerMillion { get; set; }

    public decimal OutputPerMillion { get; set; }
}

public sealed class AiPricingOptions
{
    public const string SectionName = "AI:Pricing";

    public Dictionary<string, ModelPrice> Models { get; init; } = new(StringComparer.OrdinalIgnoreCase);

    /// <returns>Cost in USD, or null when the model has no price (it is then tracked by tokens only).</returns>
    public decimal? CostOf(string? model, long inputTokens, long outputTokens) =>
        model is not null && Models.TryGetValue(model, out var price)
            ? ((inputTokens * price.InputPerMillion) + (outputTokens * price.OutputPerMillion)) / 1_000_000m
            : null;
}
