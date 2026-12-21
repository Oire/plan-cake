using AwesomeAssertions;
using Oire.PlanCake.Utils;
using Oire.PlanCake.Utils.Constants;
using Xunit;

namespace Oire.PlanCake.Tests;

public class LanguageListTests {
    [Fact]
    public void DocumentLanguages_AreTheSixInTheirOwnNames() {
        LanguageList.DocumentLanguages().Select(option => (option.Code, option.Name)).Should().Equal(
            ("en", "English"),
            ("ru", "Русский"),
            ("uk", "Українська"),
            ("fr", "Français"),
            ("he", "עברית"),
            ("de", "Deutsch")
        );
    }

    [Fact]
    public void InterfaceLanguages_WithoutCatalogs_AreTheSystemDefaultAndEnglish() {
        var options = LanguageList.InterfaceLanguages("System default", []);

        options.Should().Equal(
            new LanguageOption(App.SystemLanguageName, "System default"),
            new LanguageOption("en", "English")
        );
    }

    [Fact]
    public void InterfaceLanguages_ListEveryCatalog_InTheSupportedOrder() {
        var options = LanguageList.InterfaceLanguages("System default", ["de", "ru", "he"]);

        options.Select(option => option.Code).Should().Equal(App.SystemLanguageName, "en", "ru", "he", "de");
        options[2].Name.Should().Be("Русский");
    }

    [Fact]
    public void InterfaceLanguages_ListEnglishOnce() =>
        LanguageList.InterfaceLanguages("System default", ["en-US", "en"]).Select(option => option.Code)
            .Should().Equal(App.SystemLanguageName, "en");

    [Theory]
    [InlineData(null, "System")]
    [InlineData("", "System")]
    [InlineData("System", "System")]
    [InlineData("ru", "ru")]
    [InlineData("RU", "ru")]
    [InlineData("ru-RU", "ru")]
    [InlineData("en-US", "en")]
    [InlineData("ja", "System")] // No Japanese catalog: the Windows language, which falls back to English.
    public void Find_MatchesTheSettingToAnOption(string? configured, string expected) {
        var options = LanguageList.InterfaceLanguages("System default", ["ru"]);

        LanguageList.Find(options, configured).Code.Should().Be(expected);
    }
}
