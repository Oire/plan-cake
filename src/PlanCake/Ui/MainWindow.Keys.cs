using Serilog;
using WxKit;

namespace Oire.PlanCake.Ui;

internal sealed partial class MainWindow {
    /// <summary>
    /// Host shortcuts pressed anywhere but in the document. Keys pressed in the document never
    /// get here (see <see cref="OnDocumentAcceleratorKeyDown"/>); both paths end in
    /// <see cref="TryRunShortcut"/>, so the one table in <see cref="HostCommands"/> decides.
    /// </summary>
    /// <remarks>
    /// The char hook comes before anything else handles a key: the shortcut a menu item shows does
    /// not run its command a second time, since wxWidgets never sees a key taken here.
    /// </remarks>
    private void OnCharHook(object? sender, KeyEventArgs e) {
        var keyData = KeyData.Of(e);

        if (!TryLeaveNotesListByTab(keyData) && !TryDeleteListedNote(keyData) && !TryRunShortcut(keyData)) {
            e.Skip();
        }
    }

    /// <summary>
    /// Tab and Shift+Tab in the notes list go to the document: Tab to its first focusable
    /// element, Shift+Tab to its last. The other half of the cycle is
    /// <see cref="OnTabbedOutOfDocument"/>.
    /// </summary>
    private bool TryLeaveNotesListByTab(Keys keyData) {
        if (keyData is not (Keys.Tab or (Keys.Shift | Keys.Tab)) || !IsNotesListFocused || !documentView.IsInitialized) {
            return false;
        }

        documentView.EnterByTab(forward: keyData == Keys.Tab);
        return true;
    }

    /// <summary>
    /// Tab from the page's last element and Shift+Tab from its first go to the notes list, the
    /// window's only other tab stop, and back into the page while the list is hidden.
    /// </summary>
    private void OnTabbedOutOfDocument(object? sender, bool forward) => Defer(() => {
        if (IsNotesListVisible) {
            notesList.SetFocus();
        } else {
            documentView.EnterByTab(forward);
        }
    });

    /// <summary>Delete in the notes list deletes the selected note.</summary>
    private bool TryDeleteListedNote(Keys keyData) {
        if (keyData != Keys.Delete || !IsNotesListFocused) {
            return false;
        }

        Defer(DeleteSelectedNote);
        return true;
    }

    /// <summary>
    /// Host shortcuts pressed in the document. The browser reports them in an event of its own,
    /// bypassing the message loop and with it <see cref="OnCharHook"/>. For the same reason Windows never sees
    /// the keys that enter the menu bar there: Alt+letter and F10 are handed to it here
    /// (<see cref="MenuKeys"/>), after the host commands, so Alt+Shift+Down and the rest keep theirs.
    /// </summary>
    private void OnDocumentAcceleratorKeyDown(object? sender, DocumentKeyEventArgs e) {
        var menuAction = _menuKeys.KeyDown(e.KeyData);

        if (TryRunShortcut(e.KeyData, fromDocument: true)) {
            e.Handled = true;
            return;
        }

        e.Handled = EnterMenuBar(menuAction, e.KeyData);
    }

    /// <summary>Alt released alone in the document enters the menu bar, as it does elsewhere in Windows.</summary>
    private void OnDocumentAcceleratorKeyUp(object? sender, DocumentKeyEventArgs e) =>
        e.Handled = EnterMenuBar(_menuKeys.KeyUp(e.KeyData), e.KeyData);

    /// <summary>
    /// Enters the menu bar the way Windows does for a key it sees itself: <c>WM_SYSCOMMAND</c> with
    /// <c>SC_KEYMENU</c>, the mnemonic's character for Alt+letter (a menu without that mnemonic
    /// beeps, as it does elsewhere), none for Alt alone and F10. Posted: the key came from inside a
    /// WebView2 event, and the menu's loop must not run inside it.
    /// </summary>
    /// <returns>True when the menu bar takes the key, which then does not reach the page.</returns>
    private bool EnterMenuBar(MenuKeyAction action, Keys keyData) {
        const int WM_SYSCOMMAND = 0x0112;
        const int SC_KEYMENU = 0xF100;

        if (action == MenuKeyAction.None || _closed) {
            return false;
        }

        var character = '\0';

        if (action == MenuKeyAction.OpenMenu) {
            if (MenuKeys.CharacterOf(keyData & Keys.KeyCode) is not { } typed) {
                return false;
            }

            character = typed;
        }

        Log.Debug("Menu bar entered from the document by {Keys}", keyData);

        return NativeMethods.PostMessage(NativeHandle, WM_SYSCOMMAND, (IntPtr)SC_KEYMENU, (IntPtr)character);
    }

    private bool TryRunShortcut(Keys keyData, bool fromDocument = false) {
        if (!HostCommands.TryGetCommand(keyData, out var command)) {
            return false;
        }

        // Backspace means Back only in the document and the window's lists, never in a box the
        // user types in.
        if (keyData == Keys.Back && !fromDocument && FindFocus() is TextCtrl or ComboBox or SpinCtrl) {
            return false;
        }

        // The key may have come from inside a WebView2 event: run the command later, so that a
        // dialog it opens does not start a nested message loop inside that event.
        Defer(() => RunCommand(command, keyData));
        return true;
    }

    private void RunCommand(HostCommand command, Keys keyData) {
        Log.Debug("Host command {Command} from {Keys}", command, keyData);

        switch (command) {
            case HostCommand.Open:
                ShowOpenDialog();
                break;
            case HostCommand.OpenFromClipboard:
                OpenFromClipboard();
                break;
            case HostCommand.OpenFromLink:
                ShowOpenLinkDialog();
                break;
            case HostCommand.OpenInEditor:
                OpenInEditor();
                break;
            case HostCommand.Settings:
                ShowSettings();
                break;
            case HostCommand.Reload:
                ReloadFile();
                break;
            case HostCommand.UserManual:
                ShowUserManual();
                break;
            case HostCommand.About:
                ShowAbout();
                break;
            case HostCommand.ZoomIn:
                SetZoom(DocumentView.StepZoom(documentView.ZoomFactor, 1));
                break;
            case HostCommand.ZoomOut:
                SetZoom(DocumentView.StepZoom(documentView.ZoomFactor, -1));
                break;
            case HostCommand.ResetZoom:
                SetZoom(DocumentView.StepZoom(documentView.ZoomFactor, 0));
                break;
            case HostCommand.Back:
                MoveThroughHistory(back: true);
                break;
            case HostCommand.Forward:
                MoveThroughHistory(back: false);
                break;
            case HostCommand.SwitchPane:
                SwitchPane();
                break;
            case HostCommand.NextNote:
                MoveToNote(forward: true);
                break;
            case HostCommand.PreviousNote:
                MoveToNote(forward: false);
                break;
            case HostCommand.NextBlock:
                MoveToBlock(forward: true);
                break;
            case HostCommand.PreviousBlock:
                MoveToBlock(forward: false);
                break;
            case HostCommand.Undo:
                UndoOrRedo(redo: false);
                break;
            case HostCommand.Redo:
                UndoOrRedo(redo: true);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(command), command, null);
        }
    }
}
