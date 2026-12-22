using Microsoft.Extensions.Options;
using SkiaSharp;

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

/// <summary>The bytes are not an image the decoder understands, although the file signature looked right.</summary>
public sealed class ImageDecodeException(string message) : Exception(message);

/// <summary>Produces the Enhanced Copy of a Meme's original image (ADR-0003).</summary>
public interface IImageEnhancer
{
    /// <exception cref="ImageDecodeException">The image cannot be decoded.</exception>
    Task<EnhancedImage> EnhanceAsync(ReadOnlyMemory<byte> original, CancellationToken ct);
}

/// <summary>
/// Deterministic enhancement with SkiaSharp: applies the EXIF orientation, drops all metadata (EXIF can carry GPS
/// positions; only pixels are re-encoded), brings the size into a useful range with cubic resampling, lightly
/// sharpens upscaled images and encodes WebP. An AI upscaler can replace this behind <see cref="IImageEnhancer"/>
/// without touching the Pipeline.
/// </summary>
public sealed class BasicImageEnhancer(IOptions<ImageEnhancementOptions> options) : IImageEnhancer
{
    private const long MaxPixels = 40_000_000;

    private readonly ImageEnhancementOptions _options = options.Value;

    public Task<EnhancedImage> EnhanceAsync(ReadOnlyMemory<byte> original, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        using var data = SKData.CreateCopy(original.Span);
        using var codec = SKCodec.Create(data) ?? throw new ImageDecodeException("Unknown or corrupt image.");

        // The codec reads only headers: a small PNG can declare 30 000 × 30 000 pixels (decompression bomb).
        var (width, height) = (codec.Info.Width, codec.Info.Height);
        if ((long)width * height > MaxPixels)
        {
            return Task.FromResult(new EnhancedImage(null, width, height, "too many pixels, kept as it is"));
        }

        if (codec.FrameCount > 1)
        {
            // Animated GIF/WebP: re-encoding every frame costs a lot and rarely helps.
            return Task.FromResult(new EnhancedImage(null, width, height, "animated, kept as it is"));
        }

        var decodeInfo = new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var decoded = new SKBitmap(decodeInfo);
        var result = codec.GetPixels(decodeInfo, decoded.GetPixels());
        if (result is not (SKCodecResult.Success or SKCodecResult.IncompleteInput))
        {
            throw new ImageDecodeException($"Decoding failed: {result}.");
        }

        using var oriented = Orient(decoded, codec.EncodedOrigin);
        var (fromWidth, fromHeight) = (oriented.Width, oriented.Height);
        var scale = TargetScale(fromWidth, fromHeight);
        var target = new SKImageInfo(
            Math.Max(1, (int)MathF.Round(fromWidth * scale)), Math.Max(1, (int)MathF.Round(fromHeight * scale)),
            SKColorType.Rgba8888, SKAlphaType.Premul);

        using var surface = SKSurface.Create(target) ?? throw new ImageDecodeException("Could not allocate the output image.");
        using (var image = SKImage.FromBitmap(oriented))
        using (var paint = new SKPaint())
        {
            if (scale > 1.01f)
            {
                paint.ImageFilter = Sharpen(); // counter the softness of upscaling
            }

            surface.Canvas.Clear(SKColors.White); // transparent areas become white: WebP lossy keeps alpha, viewers vary
            surface.Canvas.DrawImage(image, new SKRect(0, 0, target.Width, target.Height), new SKSamplingOptions(SKCubicResampler.Mitchell), paint);
        }

        using var snapshot = surface.Snapshot();
        using var encoded = snapshot.Encode(SKEncodedImageFormat.Webp, _options.Quality)
            ?? throw new ImageDecodeException("WebP encoding failed.");

        var action = scale switch
        {
            > 1.01f => $"upscaled {scale:0.0}×",
            < 0.99f => $"scaled down {1 / scale:0.0}×",
            _ => "cleaned",
        };
        return Task.FromResult(new EnhancedImage(
            encoded.ToArray(), target.Width, target.Height, $"{fromWidth}×{fromHeight} → {target.Width}×{target.Height}, {action}"));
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

    /// <summary>Draws the pixels the way the EXIF orientation says they should be shown.</summary>
    private static SKBitmap Orient(SKBitmap source, SKEncodedOrigin origin)
    {
        var (w, h) = (source.Width, source.Height);
        var swap = origin is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;

        // [ScaleX SkewX TransX; SkewY ScaleY TransY] mapping source pixels to displayed pixels.
        var matrix = origin switch
        {
            SKEncodedOrigin.TopRight => new SKMatrix(-1, 0, w, 0, 1, 0, 0, 0, 1),
            SKEncodedOrigin.BottomRight => new SKMatrix(-1, 0, w, 0, -1, h, 0, 0, 1),
            SKEncodedOrigin.BottomLeft => new SKMatrix(1, 0, 0, 0, -1, h, 0, 0, 1),
            SKEncodedOrigin.LeftTop => new SKMatrix(0, 1, 0, 1, 0, 0, 0, 0, 1),
            SKEncodedOrigin.RightTop => new SKMatrix(0, -1, h, 1, 0, 0, 0, 0, 1),
            SKEncodedOrigin.RightBottom => new SKMatrix(0, -1, h, -1, 0, w, 0, 0, 1),
            SKEncodedOrigin.LeftBottom => new SKMatrix(0, 1, 0, -1, 0, w, 0, 0, 1),
            _ => SKMatrix.Identity,
        };

        var result = new SKBitmap(new SKImageInfo(swap ? h : w, swap ? w : h, source.ColorType, source.AlphaType));
        using var canvas = new SKCanvas(result);
        canvas.SetMatrix(matrix);
        using var image = SKImage.FromBitmap(source);
        canvas.DrawImage(image, 0, 0, SKSamplingOptions.Default);
        return result;
    }

    private static SKImageFilter Sharpen()
    {
        const float k = 0.12f;
        float[] kernel = [0, -k, 0, -k, 1 + (4 * k), -k, 0, -k, 0];
        return SKImageFilter.CreateMatrixConvolution(new SKSizeI(3, 3), kernel, 1f, 0f, new SKPointI(1, 1), SKShaderTileMode.Clamp, convolveAlpha: false);
    }
}
