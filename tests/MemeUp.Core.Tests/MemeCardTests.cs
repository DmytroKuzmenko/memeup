using MemeUp.AI.Structured;
using MemeUp.Core.Memes;

namespace MemeUp.Core.Tests;

public sealed class MemeCardTests
{
    private static readonly CardExplanation Explained = new("Train cancelled", "Everyone in Germany has lived this.", "Deutsche Bahn is famous for delays.");

    private static readonly CardExplanation Ukrainian = new("Потяг скасовано", "Кожен у Німеччині це пережив.", "Deutsche Bahn славиться запізненнями.");

    public static MemeCard Valid() => new(
        "Zug fällt aus", Explained, Ukrainian, Explained, [new VocabularyItem("ausfallen", "to be cancelled", null)], null, "B1", false);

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

    [Fact]
    public void A_Russian_explanation_is_not_accepted_as_Ukrainian()
    {
        var card = Valid() with { Uk = Ukrainian with { Humour = "Это знает каждый, кто ездил на поезде." } };

        Assert.Contains(StructuredOutput.Validate(card), e => e.StartsWith("uk.humour", StringComparison.Ordinal) && e.Contains("Russian", StringComparison.Ordinal));
    }
}
