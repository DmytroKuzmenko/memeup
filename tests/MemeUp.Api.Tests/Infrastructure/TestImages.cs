using SkiaSharp;

namespace MemeUp.Api.Tests.Infrastructure;

public static class TestImages
{
    /// <summary>A valid 1×1 PNG.</summary>
    public static readonly byte[] TinyPng = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==");

    /// <summary>
    /// A 2×2 PNG no other test uses. Media is content-addressed, so tests that hide or delete an image need their own.
    /// </summary>
    public static byte[] UniquePng()
    {
        using var bitmap = new SKBitmap(2, 2);
        var bytes = Guid.NewGuid().ToByteArray();
        for (var i = 0; i < 4; i++)
        {
            bitmap.SetPixel(i % 2, i / 2, new SKColor(bytes[i * 3], bytes[(i * 3) + 1], bytes[(i * 3) + 2]));
        }

        using var image = SKImage.FromBitmap(bitmap);
        using var png = image.Encode(SKEncodedImageFormat.Png, 100);
        return png.ToArray();
    }
}
