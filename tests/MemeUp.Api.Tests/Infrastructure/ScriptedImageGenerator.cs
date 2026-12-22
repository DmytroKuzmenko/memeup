using System.Collections.Concurrent;
using Microsoft.Extensions.AI;

namespace MemeUp.Api.Tests.Infrastructure;

#pragma warning disable MEAI001 // IImageGenerator is experimental
/// <summary>An image model stand-in: returns a fixed PNG (or throws <see cref="Failure"/>) and records prompts.</summary>
public sealed class ScriptedImageGenerator : IImageGenerator
{
    public Exception? Failure { get; set; }

    public ConcurrentQueue<string> Prompts { get; } = new();

    public void Reset()
    {
        Failure = null;
        Prompts.Clear();
    }

    public Task<ImageGenerationResponse> GenerateAsync(ImageGenerationRequest request, ImageGenerationOptions? options = null, CancellationToken cancellationToken = default)
    {
        Prompts.Enqueue(request.Prompt ?? string.Empty);
        if (Failure is not null)
        {
            throw Failure;
        }

        return Task.FromResult(new ImageGenerationResponse([new DataContent(TestImages.UniquePng(), "image/png")]));
    }

    public object? GetService(Type serviceType, object? serviceKey = null) => null;

    public void Dispose()
    {
    }
}
#pragma warning restore MEAI001
