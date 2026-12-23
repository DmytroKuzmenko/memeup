using SkiaSharp;

namespace MemeUp.Core.Memes.Illustration;

/// <summary>
/// Draws a Fallback Illustration: the generated scene (or, without one, a plain gradient) with the German caption
/// in a band at the bottom, in the way memes put text on pictures. Output is a square WebP.
/// </summary>
public static class CaptionComposer
{
    public const int Size = 1024;
    private const int Margin = 48;
    private const int MaxLines = 4;

    private static readonly Lazy<SKTypeface> Font = new(() =>
    {
        using var stream = typeof(CaptionComposer).Assembly.GetManifestResourceStream("fonts/Anton-Regular.ttf")
            ?? throw new InvalidOperationException("Embedded caption font is missing.");
        return SKTypeface.FromStream(stream) ?? throw new InvalidOperationException("Caption font could not be loaded.");
    });

    public static byte[] Compose(byte[]? background, string caption)
    {
        ArgumentNullException.ThrowIfNull(caption);
        var info = new SKImageInfo(Size, Size, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var surface = SKSurface.Create(info);
        var canvas = surface.Canvas;

        using var scene = background is null ? null : SKImage.FromEncodedData(background);
        if (scene is null)
        {
            using var shader = SKShader.CreateLinearGradient(
                new SKPoint(0, 0), new SKPoint(Size, Size), [new SKColor(0xFF, 0xE9, 0xA8), new SKColor(0xB8, 0xE0, 0xD2)], SKShaderTileMode.Clamp);
            using var paint = new SKPaint { Shader = shader };
            canvas.DrawRect(0, 0, Size, Size, paint);
        }
        else
        {
            // Cover: fill the square, crop what sticks out.
            var scale = Math.Max((float)Size / scene.Width, (float)Size / scene.Height);
            var (w, h) = (scene.Width * scale, scene.Height * scale);
            canvas.DrawImage(scene, new SKRect((Size - w) / 2, (Size - h) / 2, (Size + w) / 2, (Size + h) / 2), new SKSamplingOptions(SKCubicResampler.Mitchell));
        }

        var (font, lines) = Fit(caption.Trim(), scene is null);
        using (font)
        {
            var lineHeight = font.Spacing;
            var blockHeight = (lines.Count * lineHeight) + Margin;
            var top = scene is null ? (Size - blockHeight) / 2 : Size - blockHeight - Margin;

            if (scene is not null)
            {
                using var band = new SKPaint { Color = new SKColor(0, 0, 0, 150) };
                canvas.DrawRoundRect(new SKRect(Margin / 2f, top, Size - (Margin / 2f), top + blockHeight), 24, 24, band);
            }

            using var fill = new SKPaint { Color = scene is null ? new SKColor(0x1F, 0x29, 0x37) : SKColors.White, IsAntialias = true };
            var baseline = top + (Margin / 2f) - font.Metrics.Ascent;
            foreach (var line in lines)
            {
                canvas.DrawText(line, Size / 2f, baseline, SKTextAlign.Center, font, fill);
                baseline += lineHeight;
            }
        }

        using var snapshot = surface.Snapshot();
        using var encoded = snapshot.Encode(SKEncodedImageFormat.Webp, 88);
        return encoded.ToArray();
    }

    /// <summary>The largest font size at which the caption wraps into at most <see cref="MaxLines"/> lines.</summary>
    public static (SKFont Font, List<string> Lines) Fit(string caption, bool large)
    {
        for (var size = large ? 96f : 72f; ; size -= 4)
        {
            var font = new SKFont(Font.Value, size) { Subpixel = true, Edging = SKFontEdging.Antialias };
            var lines = Wrap(caption, font, Size - (Margin * 2));
            if (lines.Count <= MaxLines || size <= 32)
            {
                return (font, lines.Count <= MaxLines ? lines : [.. lines.Take(MaxLines - 1), string.Join(' ', lines.Skip(MaxLines - 1))]);
            }

            font.Dispose();
        }
    }

    private static List<string> Wrap(string text, SKFont font, float width)
    {
        var lines = new List<string>();
        var current = string.Empty;
        foreach (var word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var candidate = current.Length == 0 ? word : $"{current} {word}";
            if (current.Length > 0 && font.MeasureText(candidate) > width)
            {
                lines.Add(current);
                current = word;
            }
            else
            {
                current = candidate;
            }
        }

        if (current.Length > 0)
        {
            lines.Add(current);
        }

        return lines;
    }
}
