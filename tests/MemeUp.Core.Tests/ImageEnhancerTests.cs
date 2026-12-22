using MemeUp.Core.Storage;
using Microsoft.Extensions.Options;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Metadata.Profiles.Exif;
using SixLabors.ImageSharp.PixelFormats;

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
    public async Task The_Enhanced_Copy_is_WebP_without_metadata()
    {
        using var source = new Image<Rgb24>(400, 300, new Rgb24(200, 30, 30));
        var exif = new ExifProfile();
        exif.SetValue(ExifTag.GPSLatitude, [new Rational(52), new Rational(31), new Rational(0)]);
        source.Metadata.ExifProfile = exif;
        using var jpeg = new MemoryStream();
        await source.SaveAsJpegAsync(jpeg);
        Assert.NotNull(Image.Identify(jpeg.ToArray()).Metadata.ExifProfile); // the input really carries a GPS position

        var enhanced = await _enhancer.EnhanceAsync(jpeg.ToArray(), CancellationToken.None);

        Assert.NotNull(enhanced.Bytes);
        Assert.Equal(".webp", ImageFormat.DetectExtension(enhanced.Bytes.AsSpan(0, ImageFormat.SignatureLength)));
        Assert.Equal((960, 720), (enhanced.Width, enhanced.Height));
        using var result = Image.Load(enhanced.Bytes);
        Assert.Null(result.Metadata.ExifProfile);
    }

    [Fact]
    public async Task Animated_images_are_kept_as_they_are()
    {
        using var gif = new Image<Rgba32>(50, 50);
        gif.Frames.AddFrame(gif.Frames.RootFrame);
        using var stream = new MemoryStream();
        await gif.SaveAsGifAsync(stream);

        var enhanced = await _enhancer.EnhanceAsync(stream.ToArray(), CancellationToken.None);

        Assert.Null(enhanced.Bytes);
        Assert.Contains("animated", enhanced.Summary, StringComparison.Ordinal);
    }
}
