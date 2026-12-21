using WxKit;
using static Oire.PlanCake.Utils.Localization;

namespace Oire.PlanCake.Utils;

/// <summary>
/// The message boxes and questions of PlanCake, all in the interface language and its reading
/// direction, over the window the user is in. Every one goes through here instead of calling
/// <see cref="MessageBox"/> directly.
/// </summary>
internal static class DialogHelper {
    /// <summary>
    /// A message with an OK button. Ask a yes-or-no question with <see cref="Confirm"/> instead.
    /// </summary>
    public static void Show(string text, string caption, MessageIcon icon) {
        using var dialog = new MessageDialog(
            ActiveWindow(), text, caption, MessageDialogStyle.Ok | MessageDialogStyle.Center | IconStyle(icon)
        );
        dialog.ShowModal();
    }

    /// <summary>
    /// Asks a yes-or-no question, Yes being the default button. Escape and the close button
    /// answer No.
    /// </summary>
    /// <returns>True when the user chose Yes.</returns>
    public static bool Confirm(string text, string caption, MessageIcon icon = MessageIcon.Question) {
        using var dialog = ConfirmationDialog(ActiveWindow(), text, caption, icon);

        return IsYes(dialog.ShowModal());
    }

    /// <summary>The dialog <see cref="Confirm"/> shows; internal for the tests.</summary>
    /// <remarks>
    /// An OK and Cancel dialog whose buttons say Yes and No: a Yes/No dialog has no cancel, so
    /// neither Escape nor the close button closes it.
    /// </remarks>
    internal static MessageDialog ConfirmationDialog(Window? parent, string text, string caption, MessageIcon icon) {
        var dialog = new MessageDialog(
            parent, text, caption,
            MessageDialogStyle.Ok | MessageDialogStyle.Cancel | MessageDialogStyle.Center | IconStyle(icon)
        );
        dialog.SetOkCancelLabels(_("&Yes"), _("&No"));

        return dialog;
    }

    /// <summary>
    /// The answer a closed confirmation gives: Yes, or No for anything else (No, Escape, the close
    /// button).
    /// </summary>
    internal static bool IsYes(int button) => button == StandardId.Ok;

    /// <summary>
    /// The dialog or main window that holds the focus, or <see langword="null"/>, for WxKit to pick
    /// the active one.
    /// </summary>
    private static Window? ActiveWindow() {
        for (var window = Window.FindFocus(); window is not null; window = window.Parent) {
            if (window is TopLevelWindow) {
                return window;
            }
        }

        return null;
    }

    private static MessageDialogStyle IconStyle(MessageIcon icon) => icon switch {
        MessageIcon.Error => MessageDialogStyle.IconError,
        MessageIcon.Warning => MessageDialogStyle.IconWarning,
        MessageIcon.Question => MessageDialogStyle.IconQuestion,
        _ => MessageDialogStyle.IconInformation,
    };
}
