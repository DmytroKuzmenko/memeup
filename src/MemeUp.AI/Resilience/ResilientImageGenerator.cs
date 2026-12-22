using System.Diagnostics;
using Microsoft.Extensions.AI;
using Polly;

namespace MemeUp.AI.Resilience;

#pragma warning disable MEAI001 // IImageGenerator is experimental in Microsoft.Extensions.AI 10.x
/// <summary>
/// One image model target: its resilience pipeline (retry, breaker, attempt timeout) and a span per call, tagged
/// like the gen_ai chat spans so image calls sit next to them in traces and in Langfuse. The prompt is not recorded.
/// </summary>
public sealed class ResilientImageGenerator(IImageGenerator inner, ResiliencePipeline pipeline, AiFeature feature, string provider, string model)
    : DelegatingImageGenerator(inner)
{
    private static readonly ActivitySource Source = new(AiTelemetry.SourceName);

    public override async Task<ImageGenerationResponse> GenerateAsync(
        ImageGenerationRequest request, ImageGenerationOptions? options = null, CancellationToken cancellationToken = default)
    {
        using var activity = Source.StartActivity($"image_generation {model}", ActivityKind.Client)
            ?.SetTag("gen_ai.operation.name", "image_generation")
            .SetTag("gen_ai.provider.name", provider)
            .SetTag("gen_ai.request.model", model)
            .SetTag("memeup.ai.feature", feature.ToString())
            .SetTag("langfuse.trace.name", $"memeup.{feature}");
        Prompts.PromptScope.Tag(activity);
        try
        {
            var response = await pipeline.ExecuteAsync(
                async ct => await base.GenerateAsync(request, options, ct).ConfigureAwait(false),
                cancellationToken).ConfigureAwait(false);
            activity?.SetTag("memeup.ai.images", response.Contents.Count);
            return response;
        }
        catch (Exception ex)
        {
            activity?.SetStatus(ActivityStatusCode.Error, ex.GetType().Name);
            throw;
        }
    }
}

/// <summary>Stands in for an unconfigured image model: the app runs without keys and fails only on use.</summary>
internal sealed class UnavailableImageGenerator(AiFeature feature) : IImageGenerator
{
    public Task<ImageGenerationResponse> GenerateAsync(
        ImageGenerationRequest request, ImageGenerationOptions? options = null, CancellationToken cancellationToken = default) =>
        throw new Routing.AiFeatureUnavailableException(feature);

    public object? GetService(Type serviceType, object? serviceKey = null) => null;

    public void Dispose()
    {
    }
}
#pragma warning restore MEAI001
