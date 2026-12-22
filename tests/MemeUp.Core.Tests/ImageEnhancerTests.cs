using System.Buffers.Binary;
using MemeUp.Core.Storage;
using Microsoft.Extensions.Options;
using SkiaSharp;

namespace MemeUp.Core.Tests;

public sealed class ImageEnhancerTests
{
    private readonly BasicImageEnhancer _enhancer = new(Options.Create(new ImageEnhancementOptions()));

    [Theory]
    [InlineData(1000, 800, 1f)] // already in range
    [InlineData(3200, 1000, 0.5f)] // too large: long side to 1600
    [InlineData(400, 300, 2.4f)] // small: short side to 720
    [InlineData(100, 100, 3f)] // tiny: at most 3×
    [InlineData(1000, 200, 1.6f)] // wide banner: upscaling stops at the long-side limit
    public void Scale_brings_the_image_into_a_useful_range(int width, int height, float expected) =>
        Assert.Equal(expected, _enhancer.TargetScale(width, height), precision: 2);

    [Fact]
    public async Task The_Enhanced_Copy_is_WebP_upright_and_without_metadata()
    {
        // Left half red, right half blue, stored sideways: EXIF orientation 6 means "rotate 90° clockwise to show".
        var jpeg = WithExifOrientation(Jpeg(400, 300, (x, _) => x < 200 ? SKColors.Red : SKColors.Blue), orientation: 6);

        var enhanced = await _enhancer.EnhanceAsync(jpeg, CancellationToken.None);

        Assert.NotNull(enhanced.Bytes);
        Assert.Equal(".webp", ImageFormat.DetectExtension(enhanced.Bytes.AsSpan(0, ImageFormat.SignatureLength)));
        Assert.Equal((720, 960), (enhanced.Width, enhanced.Height)); // rotated, then short side to 720
        using var result = SKBitmap.Decode(enhanced.Bytes);
        Assert.True(result.GetPixel(360, 100).Red > 200, "the left half is now on top");
        Assert.True(result.GetPixel(360, 860).Blue > 200, "the right half is now at the bottom");
        Assert.Equal(["VP8 "], Chunks(enhanced.Bytes)); // pixels only: no EXIF, XMP or ICC chunk
    }

    [Fact]
    public async Task Bytes_that_only_look_like_an_image_are_rejected() =>
        await Assert.ThrowsAsync<ImageDecodeException>(() =>
            _enhancer.EnhanceAsync((byte[])[0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, .. new byte[64]], CancellationToken.None));

    private static byte[] Jpeg(int width, int height, Func<int, int, SKColor> color)
    {
        using var bitmap = new SKBitmap(width, height);
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                bitmap.SetPixel(x, y, color(x, y));
            }
        }

        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Jpeg, 95);
        return data.ToArray();
    }

    /// <summary>Inserts a minimal EXIF block (APP1, one IFD entry: Orientation) right after the JPEG start marker.</summary>
    private static byte[] WithExifOrientation(byte[] jpeg, ushort orientation)
    {
        byte[] tiff = [(byte)'I', (byte)'I', 42, 0, 8, 0, 0, 0, 1, 0, 0x12, 0x01, 3, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0];
        BinaryPrimitives.WriteUInt16LittleEndian(tiff.AsSpan(18), orientation);
        byte[] payload = [.. "Exif\0\0"u8, .. tiff];
        var segment = new byte[4 + payload.Length];
        segment[0] = 0xFF;
        segment[1] = 0xE1;
        BinaryPrimitives.WriteUInt16BigEndian(segment.AsSpan(2), (ushort)(payload.Length + 2));
        payload.CopyTo(segment, 4);
        return [.. jpeg.AsSpan(0, 2), .. segment, .. jpeg.AsSpan(2)];
    }

    /// <summary>The four-letter chunk names of a WebP (RIFF) file.</summary>
    private static List<string> Chunks(byte[] webp)
    {
        var chunks = new List<string>();
        for (var at = 12; at + 8 <= webp.Length;)
        {
            chunks.Add(System.Text.Encoding.ASCII.GetString(webp, at, 4));
            var size = BinaryPrimitives.ReadInt32LittleEndian(webp.AsSpan(at + 4));
            at += 8 + size + (size & 1);
        }

        return chunks;
    }
}
