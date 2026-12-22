using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;

namespace MemeUp.AI.Budget;

/// <summary>The image counterpart of <see cref="BudgetGuardChatClient"/>: images are priced per image, not per token.</summary>
#pragma warning disable MEAI001 // IImageGenerator is experimental in Microsoft.Extensions.AI 10.x
public sealed class BudgetGuardImageGenerator(
    IImageGenerator inner,
    AiFeature feature,
    string model,
    AiBudgetGate gate,
    IOptionsMonitor<AiPricingOptions> pricing) : DelegatingImageGenerator(inner)
{
    public override async Task<ImageGenerationResponse> GenerateAsync(
        ImageGenerationRequest request, ImageGenerationOptions? options = null, CancellationToken cancellationToken = default)
    {
        await gate.EnsureAllowedAsync(feature, cancellationToken).ConfigureAwait(false);
        var response = await base.GenerateAsync(request, options, cancellationToken).ConfigureAwait(false);
        var images = Math.Max(1, response.Contents.Count);
        await gate.ChargeAsync(feature, model, 0, 0, pricing.CurrentValue.CostOfImages(model, images), cancellationToken).ConfigureAwait(false);
        return response;
    }
}
#pragma warning restore MEAI001
