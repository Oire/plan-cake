using Oire.PlanCake.Utils;
using WxKit;
using static Oire.PlanCake.Utils.Localization;

namespace Oire.PlanCake.Ui;

/// <summary>
/// Shown while a file that takes a while to read and render opens: the file's name, a progress bar
/// that only says the work goes on (Markdig reports no progress), and Cancel, which Escape
/// presses too. It closes itself, with <see cref="StandardId.Ok"/>, once the work is done,
/// however it ended; the caller reads the outcome from the task. Cancel leaves the window as it
/// was, and the work's result is dropped when it comes.
/// </summary>
internal sealed class OpeningDialog: Dialog {
    private readonly Task _work;

    /// <param name="parent">The window the dialog opens over.</param>
    /// <param name="fileName">The name of the file being opened.</param>
    /// <param name="work">Reads and renders the file; the dialog waits for it.</param>
    public OpeningDialog(Window? parent, string fileName, Task work) : base(parent, _("Opening a file")) {
        ArgumentNullException.ThrowIfNull(work);

        TextDirection.Apply(this);
        _work = work;

        var width = FromDip(376);
        var messageLabel = new StaticText(
            this, String.Empty, size: new Size(width, -1),
            style: StaticTextStyle.EllipsizeEnd | StaticTextStyle.NoAutoResize
        ) {
            Name = "messageLabel",
            LabelText = _("Opening {0}…", fileName),
        };
        var progressBar = new Gauge(this, 100, size: new Size(width, FromDip(20))) { Name = "progressBar" };
        progressBar.Pulse();
        var cancelButton = new Button(this, _("&Cancel"), StandardId.Cancel) { Name = "cancelButton" };

        var layout = new BoxSizer(Orientation.Vertical);
        layout.Add(messageLabel, SizerFlags.Default.Expand().Border(Direction.Bottom, FromDip(6)));
        layout.Add(progressBar, SizerFlags.Default.Expand());
        DialogButtons.LayOut(this, layout, cancelButton);
        Fit();
        CenterOnParent();

        // Raised as the dialog is shown, so the wait never ends before the dialog can be closed.
        Initializing += (_, e) => {
            e.Skip();
            CloseWhenDone();
        };
        cancelButton.SetFocus();
    }

    private async void CloseWhenDone() {
        // WhenAny never throws: how the work ended is the caller's to read.
        await Task.WhenAny(_work);

        // Work that was already done would go on at once, with the dialog not up yet.
        await Task.Yield();

        if (!IsDisposed && IsModal) {
            EndModal(StandardId.Ok);
        }
    }
}
