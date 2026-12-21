using AwesomeAssertions;
using Oire.PlanCake.Utils;
using WxKit;
using Xunit;

namespace Oire.PlanCake.Tests;

[Collection(LocalizationCollection.Name)]
public class DialogHelperTests: IDisposable {
    public DialogHelperTests() => Localization.SetLanguage("en-US");

    public void Dispose() {
        Localization.SetLanguage("en-US");
        GC.SuppressFinalize(this);
    }

    [Fact]
    public void Confirmation_OffersYesAndNo_AndClosesWithEscape() => Gui.Run(() => {
        using var dialog = DialogHelper.ConfirmationDialog(null, "Delete this note?", "Delete note", MessageIcon.Question);

        // An OK and Cancel dialog under other names: a Yes and No one has no cancel, so Escape and
        // the close button would do nothing.
        dialog.OkLabel.Should().Be("&Yes");
        dialog.CancelLabel.Should().Be("&No");
        dialog.Message.Should().Be("Delete this note?");
        dialog.Style.Should().HaveFlag(MessageDialogStyle.Ok)
            .And.HaveFlag(MessageDialogStyle.Cancel)
            .And.HaveFlag(MessageDialogStyle.IconQuestion)
            .And.NotHaveFlag(MessageDialogStyle.CancelDefault);
    });

    [Fact]
    public void Answer_IsYesOnlyForTheYesButton() {
        DialogHelper.IsYes(StandardId.Ok).Should().BeTrue();

        // No, Escape and the close button all end the dialog with Cancel.
        DialogHelper.IsYes(StandardId.Cancel).Should().BeFalse();
        DialogHelper.IsYes(StandardId.No).Should().BeFalse();
        DialogHelper.IsYes(StandardId.None).Should().BeFalse();
    }

    [Theory]
    [InlineData("en-US", LayoutDirection.LeftToRight)]
    [InlineData("he-IL", LayoutDirection.RightToLeft)]
    public void Messages_TakeTheDirectionOfTheLanguage(string language, LayoutDirection expected) {
        Localization.SetLanguage(language);

        // Windows' message boxes have no window to take it from but the application.
        Gui.Run(() => Application.LayoutDirection.Should().Be(expected));
    }
}
