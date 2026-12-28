using AwesomeAssertions;
using Oire.PlanCake.Ui;
using Oire.PlanCake.Utils;
using Oire.PlanCake.Utils.Enums;
using WxKit;
using DialogButtons = Oire.PlanCake.Ui.DialogButtons;
using Xunit;

namespace Oire.PlanCake.Tests;

/// <summary>
/// Hebrew mirrors every window and the page chrome, and English leaves them left to right. Each
/// window calls <c>TextDirection.Apply</c> before it makes its contents; these tests
/// build every window in both directions to prove none was missed. They also check what a mirrored
/// window must not turn around (code, links, text from the document) and the one layout of every
/// dialog's buttons, which the mirroring carries to the other side. The windows are built, never
/// shown.
/// </summary>
[Collection(LocalizationCollection.Name)]
public class TextDirectionTests: IDisposable {
    public TextDirectionTests() => Localization.SetLanguage("en-US");

    public void Dispose() {
        Localization.SetLanguage("en-US");
        GC.SuppressFinalize(this);
    }

    [Fact]
    public void EveryWindow_InHebrew_IsMirrored() {
        Localization.SetLanguage("he");
        TextDirection.IsRightToLeft.Should().BeTrue("the Hebrew catalog ships");

        Gui.Run(() => Gui.ForEach(AllWindows.Create(), window =>
            AssertDirection(window, LayoutDirection.RightToLeft)
        ));
    }

    [Fact]
    public void EveryWindow_InEnglish_IsNotMirrored() =>
        Gui.Run(() => Gui.ForEach(AllWindows.Create(), window =>
            AssertDirection(window, LayoutDirection.LeftToRight)
        ));

    [Theory]
    [InlineData("en-US", "he")]
    [InlineData("he", "en-US")]
    public void MainWindow_SwitchedToAnotherLanguage_TurnsAroundWhole(string from, string to) {
        Localization.SetLanguage(from);

        Gui.Run(() => Gui.ForEach([new MainWindow()], window => {
            Localization.SetLanguage(to);
            ((MainWindow)window).ApplyLocalization();

            AssertDirection(
                window, TextDirection.IsRightToLeft ? LayoutDirection.RightToLeft : LayoutDirection.LeftToRight
            );
        }));
    }

    [Fact]
    public void CodeAndLinkBoxes_InHebrew_StayLeftToRight() {
        Localization.SetLanguage("he");

        Gui.Run(() => {
            using var settings = new SettingsDialog(null);
            using var link = new OpenLinkDialog(null);
            using var note = new NoteDialog(null, NoteDialogMode.Add, "Excerpt", String.Empty, _ => null, NoteEnterAction.Save);

            Gui.Find(settings, "openingMarkerTextBox").LayoutDirection.Should().Be(LayoutDirection.LeftToRight, "a marker is code");
            Gui.Find(settings, "closingMarkerTextBox").LayoutDirection.Should().Be(LayoutDirection.LeftToRight, "[/usernote] must not read [usernote/]");
            Gui.Find(link, "urlTextBox").LayoutDirection.Should().Be(LayoutDirection.LeftToRight, "a link is read left to right");
            Gui.Find(note, "noteTextBox").LayoutDirection.Should().Be(LayoutDirection.RightToLeft, "a note may well be written in Hebrew");
        });
    }

    [Fact]
    public void Embed_InHebrew_KeepsLeftToRightTextInItsOwnDirection() {
        Localization.SetLanguage("he");

        TextDirection.Embed("This plan describes the work.").Should().Be("\u202AThis plan describes the work.\u202C");
        TextDirection.Embed("(see below) the work…").Should().Be("\u202A(see below) the work…\u202C");
    }

    [Theory]
    [InlineData("התוכנית מתארת את העבודה.")]
    [InlineData("12-14")]
    [InlineData("")]
    public void Embed_InHebrew_LeavesTextThatDoesNotStartLeftToRightAlone(string text) {
        Localization.SetLanguage("he");

        TextDirection.Embed(text).Should().Be(text);
    }

    [Fact]
    public void Embed_InEnglish_LeavesTheTextAlone() =>
        TextDirection.Embed("This plan describes the work.").Should().Be("This plan describes the work.");

    [Fact]
    public void NoteDialog_InHebrew_KeepsTheExcerptLeftToRight() {
        Localization.SetLanguage("he");

        Gui.Run(() => {
            using var dialog = new NoteDialog(null, NoteDialogMode.Add, "The work.", String.Empty, _ => null, NoteEnterAction.Save);

            Gui.Find(dialog, "excerptLabel").Label.Should().Be("\u202AThe work.\u202C", "its final period stays at its end");
        });
    }

    [Theory]
    [InlineData("en-US")]
    [InlineData("he")]
    public void EveryDialog_HasItsButtonsTogetherAtTheEndOfItsLastRow(string language) {
        Localization.SetLanguage(language);

        Gui.Run(() => Gui.ForEach(AllWindows.Create(), window => {
            if (window is not Dialog dialog) {
                return;
            }

            // A mirrored window counts its x coordinates from the right, so the end of the line is
            // the same number in both directions.
            var name = dialog.GetType().Name;
            dialog.Layout();
            var own = dialog.Children.OfType<Button>().Where(button => button.IsShown).ToList();
            var bottom = own.Max(button => button.Position.Y);
            var buttons = own.Where(button => button.Position.Y == bottom).ToList();
            var minimum = dialog.FromDip(DialogButtons.MinimumWidth);

            foreach (var other in dialog.Children.Where(child => child.IsShown && !buttons.Contains(child))) {
                (other.Position.Y + other.Size.Height).Should().BeLessThanOrEqualTo(bottom, "{0} has its buttons at the bottom", name);
            }

            buttons.Select(button => button.Position.X).Should().BeInAscendingOrder("{0} tabs through its buttons in their order", name);
            buttons.Should().OnlyContain(button => button.Size.Width >= minimum);
            (buttons[^1].Position.X + buttons[^1].Size.Width).Should().Be(
                dialog.ClientSize.Width - dialog.FromDip(DialogButtons.DialogBorder), "{0} has its buttons at the end of the line", name
            );

            if (buttons.Find(button => button.Id == StandardId.Cancel) is { } cancel) {
                buttons[^1].Should().BeSameAs(cancel, "{0} puts Cancel or Close last", name);
            }

            if (buttons.Find(button => button.Id == StandardId.Ok) is { } ok) {
                buttons[0].Should().BeSameAs(ok, "{0} puts the button that commits first", name);
            }
        }));
    }

    [Theory]
    [MemberData(nameof(Languages))]
    public void EveryDialog_ShowsItsLabelsAndButtonsWhole(string language) {
        Localization.SetLanguage(language);

        Gui.Run(() => Gui.ForEach(AllWindows.Create(), window => {
            window.Layout();

            // The name of the file being opened is as long as it is, and ends in an ellipsis.
            foreach (var control in Gui.Descendants(window)
                .Where(child => child.IsShown && child.Name != "messageLabel" && child is (StaticText or Button or CheckBox))) {
                var name = $"{window.GetType().Name}.{control.Name} \"{control.Label}\"";
                control.Size.Width.Should().BeGreaterThanOrEqualTo(control.BestSize.Width, "{0} must show whole in {1}", name, language);
                (control.Position.X + control.Size.Width).Should()
                    .BeLessThanOrEqualTo(control.Parent!.ClientSize.Width, "{0} must fit its window in {1}", name, language);
            }
        }));
    }

    public static TheoryData<string> Languages() => new(LanguageList.SupportedCodes);

    [Fact]
    public void PageChrome_InHebrew_IsRightToLeft() {
        Localization.SetLanguage("he-IL");

        var strings = MainWindow.PageStrings();

        strings.UiDir.Should().Be("rtl");
        strings.UiLang.Should().Be("he");
        strings.NoDocument.Should().NotBe("No file is open.");
    }

    [Fact]
    public void PageChrome_InEnglish_IsLeftToRight() {
        var strings = MainWindow.PageStrings();

        strings.UiDir.Should().Be("ltr");
        strings.NoDocument.Should().Be("No file is open.");
    }

    [Fact]
    public void PageChrome_EmptyWindowHints_NameTheKeysOfTheHostTable() {
        var strings = MainWindow.PageStrings();

        strings.NoDocumentHints.Should().Equal(
            "To open a Markdown file, press Ctrl+O.",
            "To open one from a link, press Ctrl+L.",
            "You can also drag a Markdown file here.",
            "For the user manual, press F1."
        );
    }

    [Fact]
    public void Windows_CoverEveryFormOfTheApplication() => Gui.Run(() => {
        var built = new List<Type>();
        Gui.ForEach(AllWindows.Create(), window => built.Add(window.GetType()));

        built.Should().BeEquivalentTo(AllWindows.Types, "a new window must be checked in both directions too");
    });

    /// <summary>
    /// The window and everything in it, but the document (whose direction is the page's own) and
    /// the boxes that hold code, a link or the English release notes.
    /// </summary>
    private static void AssertDirection(TopLevelWindow window, LayoutDirection expected) {
        var name = window.GetType().Name;
        window.LayoutDirection.Should().Be(expected, "{0} takes the direction of the language", name);

        foreach (var child in Gui.Descendants(window)) {
            if (child is DocumentView || child.Name is "openingMarkerTextBox" or "closingMarkerTextBox" or "urlTextBox" or "releaseNotesTextBox") {
                child.LayoutDirection.Should().Be(LayoutDirection.LeftToRight);
            } else if (child is not LiveRegion) {
                // A live region shows nothing to turn around.
                child.LayoutDirection.Should().Be(expected, "{0} in {1} goes with its window", child.Name, name);
            }

            if (child is NotesListView list) {
                list.AreHeadersRightToLeft.Should().Be(expected == LayoutDirection.RightToLeft, "the headers name the columns under them");
            }
        }
    }
}
