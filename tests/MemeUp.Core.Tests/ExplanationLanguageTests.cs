using MemeUp.Core.Content;
using MemeUp.Core.Memes;

namespace MemeUp.Core.Tests;

public sealed class ExplanationLanguageTests
{
    [Theory]
    [InlineData("Потяги в Німеччині рідко приходять вчасно.", true)]
    [InlineData("Їжак і ґанок: це українська.", true)]
    [InlineData("Поезда в Германии редко приходят вовремя, это смешно.", false)] // ы/э/ё give Russian away
    [InlineData("Trains are rarely on time.", false)]
    [InlineData("", false)]
    public void Ukrainian_is_told_apart_from_Russian_and_Latin(string text, bool ukrainian) =>
        Assert.Equal(ukrainian, LanguageChecks.IsUkrainian(text));

    [Fact]
    public void German_and_English_must_not_contain_Cyrillic()
    {
        Assert.NotEmpty(LanguageChecks.Problems("Die Bahn ist спізнюється.", ExplanationLanguage.De));
        Assert.Empty(LanguageChecks.Problems("Die Bahn ist oft zu spät, äußerst ärgerlich.", ExplanationLanguage.De));
    }

    [Fact]
    public void A_localized_text_needs_all_three_languages_in_the_right_script()
    {
        Assert.Equal(["explanation: en, uk and de are all required."], new LocalizedText("On time.", "Вчасно.", "").Validate("explanation"));

        var problems = new LocalizedText("On time.", "Вовремя, это шутка.", "Pünktlich, на жаль.").Validate("explanation").ToList();
        Assert.Contains(problems, p => p.StartsWith("explanation.uk", StringComparison.Ordinal) && p.Contains("Russian", StringComparison.Ordinal));
        Assert.Contains(problems, p => p.StartsWith("explanation.de", StringComparison.Ordinal) && p.Contains("Cyrillic", StringComparison.Ordinal));
        Assert.Empty(GeneratedTaskTests.Explain("On time.").Validate("explanation"));
    }

    [Fact]
    public void Generated_explanations_reach_the_task_in_every_language()
    {
        var task = GeneratedTaskTests.ValidSet().Tasks[0].ToTaskItem();

        Assert.Equal("The joke is that trains are rarely on time.", task.ExplanationFor(ExplanationLanguage.En));
        Assert.Equal("Пояснення українською.", task.ExplanationFor(ExplanationLanguage.Uk));
        Assert.Equal("Eine Erklärung auf Deutsch.", task.ExplanationFor(ExplanationLanguage.De));
    }

    [Fact]
    public void A_task_without_translations_falls_back_to_its_English_text()
    {
        var task = new TaskItem { ExplanationText = "Verspätung = delay." };

        Assert.Equal("Verspätung = delay.", task.ExplanationFor(ExplanationLanguage.De));

        task.ExplanationTranslations = new() { ["en"] = "stale", ["de"] = "" };
        Assert.Equal("Verspätung = delay.", task.ExplanationFor(ExplanationLanguage.En)); // English is the source text
        Assert.Equal("Verspätung = delay.", task.ExplanationFor(ExplanationLanguage.De)); // empty means missing
    }
}
