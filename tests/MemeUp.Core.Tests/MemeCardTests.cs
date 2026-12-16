using MemeUp.AI.Structured;
using MemeUp.Core.Memes;

namespace MemeUp.Core.Tests;

public sealed class MemeCardTests
{
    private static readonly CardExplanation Explained = new("Train cancelled", "Everyone in Germany has lived this.", "Deutsche Bahn is famous for delays.");

    public static MemeCard Valid() => new(
        "Zug fällt aus", Explained, Explained, Explained, [new VocabularyItem("ausfallen", "to be cancelled", null)], null, "B1", false);

    [Fact]
    public void A_complete_card_is_valid() => Assert.Empty(StructuredOutput.Validate(Valid()));

    [Fact]
    public void Unknown_cefr_levels_and_missing_explanations_are_reported()
    {
        var card = Valid() with { CefrLevel = "C2", Uk = Explained with { Humour = "" }, Vocabulary = [] };

        var errors = StructuredOutput.Validate(card);

        Assert.Contains(errors, e => e.Contains("cefrLevel", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.StartsWith("uk:", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("vocabulary", StringComparison.Ordinal));
    }
}
