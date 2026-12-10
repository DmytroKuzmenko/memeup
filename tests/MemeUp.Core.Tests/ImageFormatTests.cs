using MemeUp.Core.Storage;

namespace MemeUp.Core.Tests;

public sealed class ImageFormatTests
{
    [Theory]
    [InlineData(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0 }, ".png")]
    [InlineData(new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 0, 0, 0, 0, 0, 0, 0, 0 }, ".jpg")]
    [InlineData(new byte[] { (byte)'G', (byte)'I', (byte)'F', (byte)'8', (byte)'9', (byte)'a', 0, 0, 0, 0, 0, 0 }, ".gif")]
    [InlineData(new byte[] { (byte)'R', (byte)'I', (byte)'F', (byte)'F', 0, 0, 0, 0, (byte)'W', (byte)'E', (byte)'B', (byte)'P' }, ".webp")]
    public void Detects_supported_formats_by_signature(byte[] header, string extension) =>
        Assert.Equal(extension, ImageFormat.DetectExtension(header));

    [Fact]
    public void Rejects_everything_else() =>
        Assert.Null(ImageFormat.DetectExtension("<svg onload=alert(1)>"u8));
}
