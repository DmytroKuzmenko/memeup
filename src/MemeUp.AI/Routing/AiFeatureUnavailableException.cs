namespace MemeUp.AI.Routing;

public enum AiUnavailableReason
{
    /// <summary>No model is configured for the feature, or its model has no price.</summary>
    NotConfigured,

    /// <summary>The global kill switch (AI:Budget:Enabled) is off.</summary>
    Disabled,

    /// <summary>The feature's or the total daily budget is spent.</summary>
    BudgetExhausted,
}

/// <summary>
/// The feature cannot be used right now. Callers degrade gracefully; the API turns this into a 503 problem
/// with type <c>ai-unavailable</c>, so the UI can say "try again later" instead of failing.
/// </summary>
public sealed class AiFeatureUnavailableException : InvalidOperationException
{
    public AiFeatureUnavailableException(AiFeature feature, AiUnavailableReason reason = AiUnavailableReason.NotConfigured)
        : base(MessageFor(feature, reason))
    {
        Feature = feature;
        Reason = reason;
    }

    public AiFeatureUnavailableException()
    {
    }

    public AiFeatureUnavailableException(string message)
        : base(message)
    {
    }

    public AiFeatureUnavailableException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    public AiFeature? Feature { get; }

    public AiUnavailableReason Reason { get; }

    private static string MessageFor(AiFeature feature, AiUnavailableReason reason) => reason switch
    {
        AiUnavailableReason.Disabled => $"AI is switched off (AI:Budget:Enabled=false); '{feature}' is unavailable.",
        AiUnavailableReason.BudgetExhausted => $"Today's AI budget for '{feature}' is spent.",
        _ => $"No model is configured for AI feature '{feature}'. Set AI:Features:{feature}:Provider and :Model, and the model's price under AI:Pricing:Models.",
    };
}
