using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using Oire.PlanCake.Utils;
using Oire.PlanCake.Utils.Constants;
using Xunit;

namespace Oire.PlanCake.Tests;

[Collection(LocalizationCollection.Name)]
public partial class LocalizationTests: IDisposable {
    public void Dispose() {
        Localization.SetLanguage("en-US");
        GC.SuppressFinalize(this);
    }

    /// <summary>The languages PlanCake ships a catalog for: every supported one but English, the source.</summary>
    public static TheoryData<string> ShippedLanguages() =>
        new(LanguageList.SupportedCodes.Where(code => code != LanguageList.English));

    [Fact]
    public void GetCurrentCulture_WithNoCatalogForTheLanguage_FallsBackToEnglish() {
        // No catalog ships for Japanese, so the resolver must land on en-US rather than throwing
        // or returning a culture we cannot serve.
        Localization.SetLanguage("ja-JP");

        Localization.GetCurrentCulture().Name.Should().Be("en-US");
    }

    [Fact]
    public void Underscore_WithNoCatalog_ReturnsTheSourceString() {
        Localization.SetLanguage("en-US");

        Localization._("Unable to start the program up. Please contact the developer.")
            .Should().Be("Unable to start the program up. Please contact the developer.");
    }

    [Theory]
    [MemberData(nameof(ShippedLanguages))]
    public void ShippedCatalog_LoadsAndTranslates(string language) {
        // A regional name finds the neutral catalog, as the Windows language does.
        Localization.SetLanguage($"{language}-{RegionOf(language)}");

        Localization.GetCurrentCulture().Name.Should().Be(language);
        Localization._("&File").Should().NotBe("&File");
        Localization._n("Removed {0} note", "Removed {0} notes", 5, 5).Should().Contain("5").And.NotBe("Removed 5 notes");
    }

    [Theory]
    [MemberData(nameof(ShippedLanguages))]
    public void ShippedCatalog_TranslatesEveryMessageOfTheTemplate(string language) {
        var messages = ReadMessages(Path.Combine(language, $"{App.Name}.po"));

        messages.Keys.Should()
            .BeEquivalentTo(ReadMessages("messages.pot").Keys, "a message the {0} catalog lacks shows in English", language);
        messages.Where(message => message.Value.Translations.Count == 0 || message.Value.Translations.Contains(String.Empty))
            .Select(message => message.Key).Should().BeEmpty("an empty translation shows in English");
    }

    [Theory]
    [MemberData(nameof(ShippedLanguages))]
    public void ShippedCatalog_HasNoFuzzyEntries(string language) {
        // A compiled catalog leaves a fuzzy entry out, so the text would show in English while the
        // catalog looks translated.
        File.ReadLines(Path.Combine(LocaleFolder(), language, $"{App.Name}.po"))
            .Where(line => line.StartsWith("#,", StringComparison.Ordinal) && line.Contains("fuzzy", StringComparison.Ordinal))
            .Should().BeEmpty();
    }

    [Theory]
    [MemberData(nameof(ShippedLanguages))]
    public void ShippedCatalog_KeepsThePlaceholdersOfEveryMessage(string language) {
        foreach (var (source, translations) in ReadMessages(Path.Combine(language, $"{App.Name}.po")).Values) {
            foreach (var translation in translations) {
                Placeholders(translation).Except(Placeholders(source)).Should()
                    .BeEmpty("\"{0}\" has no such argument, and formatting \"{1}\" would throw", source, translation);
            }
        }
    }

    [Theory]
    [InlineData(1, "1 заметка")]
    [InlineData(3, "3 заметки")]
    [InlineData(5, "5 заметок")]
    [InlineData(21, "21 заметка")]
    [InlineData(112, "112 заметок")]
    public void ShippedCatalog_UsesTheLanguagesPluralRule(int count, string expected) {
        Localization.SetLanguage("ru");

        Localization._n("{0} note", "{0} notes", count, count).Should().Be(expected);
    }

    [Fact]
    public void InterfaceLanguages_OfferEveryShippedCatalog() =>
        LanguageList.InterfaceLanguages("System default").Select(option => option.Code).Should()
            .Equal([App.SystemLanguageName, .. LanguageList.SupportedCodes]);

    private static string RegionOf(string language) => language switch {
        "uk" => "UA",
        "he" => "IL",
        "en" => "US",
        _ => language.ToUpperInvariant(),
    };

    private static IEnumerable<string> Placeholders(string text) =>
        Placeholder().Matches(text).Select(match => match.Value);

    [GeneratedRegex(@"\{\d+(:[^}]*)?\}")]
    private static partial Regex Placeholder();

    /// <summary>
    /// <c>src/PlanCake/locale</c> in the source tree, found from this file's path, so the tests
    /// find it whatever their output folder.
    /// </summary>
    private static string LocaleFolder([CallerFilePath] string testFile = "") => Path.Combine(
        Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(testFile)))!, "src", "PlanCake", "locale"
    );

    /// <summary>
    /// The messages of a template or a catalog, each with its translations (one for each plural
    /// form) and its source text, the plural included. The key is the message ID, with U+0004 between a context (<c>_p</c>) and the ID.
    /// </summary>
    private static Dictionary<string, (string Source, List<string> Translations)> ReadMessages(string file) {
        var path = Path.Combine(LocaleFolder(), file);
        var messages = new Dictionary<string, (string Source, List<string> Translations)>(StringComparer.Ordinal);
        var context = String.Empty;
        var id = new StringBuilder();
        var plural = new StringBuilder();
        List<StringBuilder> translations = [];
        StringBuilder? current = null;

        foreach (var line in File.ReadLines(path).Append(String.Empty)) {
            if (line.StartsWith('"')) {
                current?.Append(Unquote(line));
            } else if (line.StartsWith("msgctxt ", StringComparison.Ordinal)) {
                context = Unquote(line["msgctxt ".Length..]) + '\u0004';
            } else if (line.StartsWith("msgid ", StringComparison.Ordinal)) {
                current = id = new StringBuilder(context + Unquote(line["msgid ".Length..]));
            } else if (line.StartsWith("msgid_plural ", StringComparison.Ordinal)) {
                current = plural = new StringBuilder(Unquote(line["msgid_plural ".Length..]));
            } else if (line.StartsWith("msgstr", StringComparison.Ordinal)) {
                current = new StringBuilder(Unquote(line[(line.IndexOf(' ', StringComparison.Ordinal) + 1)..]));
                translations.Add(current);
            } else if (line.Length == 0) {
                // The header's empty ID is not a message.
                if (id.Length > 0) {
                    messages.Add(id.ToString(), ($"{id}\n{plural}", [.. translations.Select(text => text.ToString())]));
                }

                (context, id, plural, translations, current) = (String.Empty, new StringBuilder(), new StringBuilder(), [], null);
            }
        }

        messages.Should().NotBeEmpty("{0} holds the messages", path);

        return messages;
    }

    /// <summary>A quoted PO string without its quotes and escapes (<c>\"</c>, <c>\\</c>, <c>\n</c>, <c>\t</c>).</summary>
    private static string Unquote(string quoted) {
        var text = quoted.Trim()[1..^1];
        var result = new StringBuilder(text.Length);

        for (var index = 0; index < text.Length; index++) {
            if (text[index] == '\\' && index + 1 < text.Length) {
                index++;
                result.Append(text[index] switch {
                    'n' => '\n',
                    't' => '\t',
                    var escaped => escaped,
                });
            } else {
                result.Append(text[index]);
            }
        }

        return result.ToString();
    }
}
