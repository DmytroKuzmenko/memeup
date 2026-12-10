namespace MemeUp.AI.Routing;

/// <summary>Thrown when a feature is used but no model is configured for it.</summary>
public sealed class AiFeatureUnavailableException : InvalidOperationException
{
    public AiFeatureUnavailableException(AiFeature feature)
        : base($"No model is configured for AI feature '{feature}'. Set AI:Features:{feature}:Provider and :Model.") =>
        Feature = feature;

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
}
