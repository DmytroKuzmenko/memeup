using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Webp;
using SixLabors.ImageSharp.Processing;
using SixLabors.ImageSharp.Processing.Processors.Transforms;

namespace MemeUp.Core.Storage;

public sealed class ImageEnhancementOptions
{
    public const string SectionName = "Media:Enhancement";

    /// <summary>Images whose shorter side is below this are upscaled to it (at most <see cref="MaxUpscale"/>×).</summary>
    public int MinShortSide { get; set; } = 720;

    /// <summary>Images whose longer side is above this are scaled down: memes do not need more, learners pay the bytes.</summary>
    public int MaxLongSide { get; set; } = 1600;

    public float MaxUpscale { get; set; } = 3f;

    /// <summary>WebP quality of the Enhanced Copy (0–100).</summary>
    public int Quality { get; set; } = 85;
}

/// <summary>The result of enhancing an image; <see cref="Bytes"/> is null when the original is kept as it is.</summary>
public sealed record EnhancedImage(byte[]? Bytes, int Width, int Height, string Summary);

/// <summary>Produces the Enhanced Copy of a Meme's original image (ADR-0003).</summary>
public interface IImageEnhancer
{
    Task<EnhancedImage> EnhanceAsync(ReadOnlyMemory<byte> original, CancellationToken ct);
}

/// <summary>
/// Deterministic enhancement: fixes orientation, strips metadata (EXIF can carry GPS positions), brings the size into
/// a useful range with a Lanczos filter, lightly sharpens upscaled images and re-encodes as WebP. An AI upscaler can
/// replace this behind <see cref="IImageEnhancer"/> without touching the Pipeline.
/// </summary>
public sealed class BasicImageEnhancer(Microsoft.Extensions.Options.IOptions<ImageEnhancementOptions> options) : IImageEnhancer
{
    private const long MaxPixels = 40_000_000;

    private readonly ImageEnhancementOptions _options = options.Value;

    public async Task<EnhancedImage> EnhanceAsync(ReadOnlyMemory<byte> original, CancellationToken ct)
    {
        // Identify reads only headers: a small PNG can declare 30 000 × 30 000 pixels (decompression bomb).
        var info = Image.Identify(original.Span);
        if ((long)info.Width * info.Height > MaxPixels)
        {
            return new EnhancedImage(null, info.Width, info.Height, "too many pixels, kept as it is");
        }

        if (info.FrameMetadataCollection.Count > 1)
        {
            // Animated GIF/WebP: re-encoding every frame costs a lot and rarely helps.
            return new EnhancedImage(null, info.Width, info.Height, "animated, kept as it is");
        }

        using var image = Image.Load(original.Span);

        var (fromWidth, fromHeight) = (image.Width, image.Height);
        var scale = TargetScale(fromWidth, fromHeight);

        image.Mutate(x =>
        {
            x.AutoOrient();
            if (Math.Abs(scale - 1f) > 0.01f)
            {
                x.Resize(Math.Max(1, (int)MathF.Round(image.Width * scale)), Math.Max(1, (int)MathF.Round(image.Height * scale)), new LanczosResampler(3));
            }

            if (scale > 1.01f)
            {
                x.GaussianSharpen(0.6f); // counter the softness of upscaling without ringing
            }
        });

        image.Metadata.ExifProfile = null;
        image.Metadata.XmpProfile = null;
        image.Metadata.IptcProfile = null;

        using var output = new MemoryStream();
        await image.SaveAsWebpAsync(output, new WebpEncoder { Quality = _options.Quality, FileFormat = WebpFileFormatType.Lossy }, ct).ConfigureAwait(false);

        var action = scale switch
        {
            > 1.01f => $"upscaled {scale:0.0}×",
            < 0.99f => $"scaled down {1 / scale:0.0}×",
            _ => "cleaned",
        };
        return new EnhancedImage(output.ToArray(), image.Width, image.Height, $"{fromWidth}×{fromHeight} → {image.Width}×{image.Height}, {action}");
    }

    public float TargetScale(int width, int height)
    {
        var shortSide = Math.Min(width, height);
        var longSide = Math.Max(width, height);

        if (longSide > _options.MaxLongSide)
        {
            return (float)_options.MaxLongSide / longSide;
        }

        if (shortSide < _options.MinShortSide)
        {
            // Never let upscaling push the long side over the limit.
            var up = Math.Min((float)_options.MinShortSide / shortSide, _options.MaxUpscale);
            return Math.Min(up, (float)_options.MaxLongSide / longSide);
        }

        return 1f;
    }
}
