using AwesomeAssertions;
using Oire.PlanCake.Ui;
using Oire.PlanCake.Utils;
using Oire.PlanCake.Utils.Enums;
using WxKit;
using Xunit;

namespace Oire.PlanCake.Tests;

/// <summary>
/// The reason the Settings dialog shows next to markers that cannot be used, and the choices it
/// offers.
/// </summary>
[Collection(LocalizationCollection.Name)]
public class SettingsDialogTests {
    public SettingsDialogTests() {
        // The reasons are asserted in English, the language of the source strings.
        Localization.SetLanguage("en-US");
    }

    [Theory]
    [InlineData("[usernote]", "[/usernote]")]
    [InlineData("!USERNOTE!", "")]
    [InlineData("#note", "/note#")]
    [InlineData("a\"b", "c\"d")]
    public void DescribeMarkersError_AcceptsUsableMarkers(string opening, string closing) =>
        SettingsDialog.DescribeMarkersError(opening, closing).Should().BeNull();

    [Theory]
    [InlineData("", "[/usernote]", "The opening marker cannot be empty.")]
    [InlineData(" [note]", "[/note]", "A marker cannot start or end with a space.")]
    [InlineData("[note]", "[/note] ", "A marker cannot start or end with a space.")]
    [InlineData("[no\nte]", "[/note]", "A marker cannot contain a line break.")]
    [InlineData("[note]", "[note]", "The closing marker must differ from the opening marker.")]
    [InlineData("\"note", "note\"", "A marker cannot start or end with a double quote.")]
    public void DescribeMarkersError_GivesTheReason(string opening, string closing, string expected) =>
        SettingsDialog.DescribeMarkersError(opening, closing).Should().Be(expected);

    [Fact]
    public void MarkersErrorText_SaysItIsAnErrorInWords() {
        SettingsDialog.MarkersErrorText(null).Should().BeEmpty();
        SettingsDialog.MarkersErrorText("A marker cannot contain a line break.")
            .Should().Be("Error: A marker cannot contain a line break.");
    }

    [Fact]
    public void ErrorColor_StandsOutAgainstTheDialogAndItsTabs() {
        // The light theme's dialog face, and the white of a tab.
        ContrastRatio(SettingsDialog.ErrorColor, new Color(0xF0, 0xF0, 0xF0)).Should().BeGreaterThanOrEqualTo(4.5);
        ContrastRatio(SettingsDialog.ErrorColor, new Color(0xFF, 0xFF, 0xFF)).Should().BeGreaterThanOrEqualTo(4.5);
    }

    [Fact]
    public void NoteEnterChoices_AreShortAndTheLabelNamesCtrlEnter() =>
        Gui.Run(() => {
            using var dialog = new SettingsDialog(null);

            ((Choice)Gui.Find(dialog, "noteEnterComboBox")).Strings.Should().Equal("Saves the note", "Starts a new line");
            Unwrapped(Gui.Find(dialog, "noteEnterLabel")).Should().Be("Enter in the note dialo&g (Ctrl+Enter does the other):");
        });

    [Fact]
    public void DefaultAppButton_IsOnTheAdvancedTabAfterItsLabel() =>
        Gui.Run(() => {
            using var dialog = new SettingsDialog(null);
            var advanced = Gui.Find(dialog, "advancedTab");
            var button = Gui.Find(dialog, "defaultAppButton");
            var label = Gui.Find(dialog, "defaultAppLabel");

            button.Should().BeOfType<Button>();
            button.Label.Should().Be("Choose PlanCake for &Markdown files in Windows Settings...");
            advanced.Children.Should().ContainInConsecutiveOrder(label, button);
        });

    [Fact]
    public void EveryField_ComesRightAfterItsLabel() =>
        Gui.Run(() => {
            using var dialog = new SettingsDialog(null);

            // A screen reader names a field by the label made just before it.
            foreach (var field in Gui.Descendants(dialog).Where(window => window is Choice or TextCtrl)) {
                var siblings = field.Parent!.Children;
                var before = siblings[siblings.ToList().IndexOf(field) - 1];

                before.Should().BeOfType<StaticText>("{0} needs its label before it", field.Name);
                before.Label.Should().Contain("&").And.EndWith(":");
            }
        });

    [Theory]
    [MemberData(nameof(Languages))]
    public void Choices_ShowWholeInEveryLanguage(string language) {
        Localization.SetLanguage(language);

        Gui.Run(() => {
            using var dialog = new SettingsDialog(null);
            dialog.Layout();

            foreach (var choice in Gui.Descendants(dialog).OfType<Choice>()) {
                // The closed box shows the item beside its arrow, inside its border.
                var room = choice.Size.Width - dialog.FromDip(17 + 8);

                foreach (var item in choice.Strings) {
                    choice.GetTextExtent(item).Width.Should()
                        .BeLessThanOrEqualTo(room, "\"{0}\" in {1} must show whole while the box is closed", item, language);
                }
            }
        });
    }

    public static TheoryData<string> Languages() => new(LanguageList.SupportedCodes);

    /// <summary>The text of a label as it was written, without the line breaks of its wrapping.</summary>
    private static string Unwrapped(Window label) => label.Label.Replace("\n", " ", StringComparison.Ordinal);

    /// <summary>The WCAG contrast ratio of two opaque colors.</summary>
    private static double ContrastRatio(Color first, Color second) {
        var one = Luminance(first);
        var other = Luminance(second);

        return (Math.Max(one, other) + 0.05) / (Math.Min(one, other) + 0.05);
    }

    private static double Luminance(Color color) =>
        (0.2126 * Linear(color.R)) + (0.7152 * Linear(color.G)) + (0.0722 * Linear(color.B));

    private static double Linear(byte channel) {
        var value = channel / 255.0;

        return value <= 0.04045 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
    }

    [Fact]
    public void UpdateIntervalOptions_OfferEveryIntervalOnceMostFrequentFirst() {
        var options = SettingsDialog.UpdateIntervalOptions();

        options.Select(option => option.Interval).Should().Equal(Enum.GetValues<UpdateCheckInterval>());
        options.Select(option => option.Text).Should()
            .Equal("Once a day", "Every 3 days", "Once a week", "Once a month", "Never");
    }
}
