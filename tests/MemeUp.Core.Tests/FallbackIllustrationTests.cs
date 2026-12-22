using MemeUp.AI.Structured;
using MemeUp.Core.Memes;
using MemeUp.Core.Memes.Illustration;
using MemeUp.Core.Storage;
using SkiaSharp;

namespace MemeUp.Core.Tests;

public sealed class FallbackIllustrationTests
{
    [Theory]
    [InlineData("A commuter in the style of Pixar waits on a platform.")]
    [InlineData("Two colleagues, à la Simpsons, at a coffee machine.")]
    [InlineData("An office scene inspired by Studio Ghibli.")]
    public void A_brief_must_not_point_the_image_model_at_a_style(string scene) =>
        Assert.Contains(StructuredOutput.Validate(new IllustrationBrief(scene, "Wenn der Zug pünktlich kommt")), e => e.StartsWith("scene:", StringComparison.Ordinal));

    [Fact]
    public void A_brief_must_not_name_the_meme_source()
    {
        var brief = new IllustrationBrief("A man reads the newspaper while Loriot's egg cools.", "Das Ei ist hart!");

        Assert.Equal(["scene: must not name 'Loriot' from the source."], brief.NamesFrom("Loriot, Das Frühstücksei (1978)"));
        Assert.Empty(new IllustrationBrief("A couple at breakfast, one points at a boiled egg.", "Das Ei ist hart!").NamesFrom("Loriot, Das Frühstücksei (1978)"));
    }

    [Fact]
    public void The_caption_goes_on_a_square_WebP_with_or_without_a_scene()
    {
        using var scene = new SKBitmap(1536, 1024);
        scene.Erase(SKColors.SkyBlue);
        using var image = SKImage.FromBitmap(scene);
        using var png = image.Encode(SKEncodedImageFormat.Png, 100);

        foreach (var background in new[] { png.ToArray(), null })
        {
            var bytes = CaptionComposer.Compose(background, "Wenn der Zug ausnahmsweise pünktlich kommt");

            Assert.Equal(".webp", ImageFormat.DetectExtension(bytes.AsSpan(0, ImageFormat.SignatureLength)));
            using var result = SKBitmap.Decode(bytes);
            Assert.Equal((CaptionComposer.Size, CaptionComposer.Size), (result.Width, result.Height));
        }
    }

    [Fact]
    public void Long_captions_shrink_to_fit_four_lines()
    {
        var caption = string.Join(' ', Enumerable.Repeat("Donaudampfschifffahrtsgesellschaft", 6));

        var (font, lines) = CaptionComposer.Fit(caption, large: false);
        using (font)
        {
            Assert.InRange(lines.Count, 1, 4);
            Assert.True(font.Size < 72);
        }
    }

    [Fact]
    public void The_caption_font_has_every_German_letter()
    {
        var (font, _) = CaptionComposer.Fit("x", large: false);
        using (font)
        {
            Assert.True(font.ContainsGlyphs("ÄÖÜäöüß„“–…"));
        }
    }
}
