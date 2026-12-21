using NetSparkleUpdater;
using NetSparkleUpdater.Enums;
using Oire.PlanCake.Utils;
using WxKit;
using static Oire.PlanCake.Utils.Localization;

namespace Oire.PlanCake.Ui;

/// <summary>
/// Says that a new version is out, shows what changed, and asks what to do: install it, skip this
/// version, or be reminded later. It doesn't block the window behind it. A critical update can only
/// be installed or put off by closing the window.
/// </summary>
internal sealed class UpdateAvailableDialog: Dialog {
    /// <summary>Raised once, with what the user chose, or <see cref="UpdateAvailableResult.None"/> when they closed the window.</summary>
    public event Action<UpdateAvailableResult>? Responded;

    private bool _responded;

    public UpdateAvailableDialog(Window? parent, IReadOnlyList<AppCastItem> updates, string installedVersion, bool showSkip, bool showRemind, bool showReleaseNotes)
        : base(parent, _("Software Update"), style: DialogStyle.Default | DialogStyle.ResizeBorder) {
        TextDirection.Apply(this);
        var newest = ReleaseNotes.Newest(updates);
        var isCritical = updates.Any(update => update.IsCriticalUpdate);

        var header = new StaticText(this, _("A new version of PlanCake is available"));
        using (var font = new Font(12, FontFamily.Default, FontStyle.Normal, FontWeight.Bold)) {
            header.Font = font;
        }

        var info = _("PlanCake {0} is available. You have {1}. Would you like to download and install it now?", newest?.Version ?? String.Empty, installedVersion);
        if (isCritical) {
            info += "\n" + _("This is a critical update, so it can't be skipped.");
        }

        var infoLabel = new StaticText(this, info);
        infoLabel.Wrap(FromDip(500));

        var layout = new BoxSizer(Orientation.Vertical);
        layout.Add(header, SizerFlags.Default.Border(Direction.Bottom, FromDip(8)));
        layout.Add(infoLabel, SizerFlags.Default.Expand().Border(Direction.Bottom, FromDip(8)));

        if (showReleaseNotes) {
            // The label comes right before the box, so a screen reader names the box by it.
            var notesLabel = new StaticText(this, _("Release &notes:"));
            var notes = new TextCtrl(
                this, ReleaseNotes.Describe(updates),
                style: TextCtrlStyle.MultiLine | TextCtrlStyle.ReadOnly | TextCtrlStyle.Rich2,
                size: FromDip(new Size(520, 260))
            ) { Name = "releaseNotesTextBox" };

            // The notes are in English whatever the interface language is.
            TextDirection.KeepLeftToRight(notes);
            layout.Add(notesLabel, SizerFlags.Default.Border(Direction.Bottom, FromDip(3)));
            layout.Add(notes, new SizerFlags(1).Expand());
        }

        var installButton = new Button(this, _("&Install Update"));
        var skipButton = new Button(this, _("&Skip This Version"));
        var remindButton = new Button(this, _("&Remind Me Later"));
        installButton.Click += (_, _) => Respond(UpdateAvailableResult.InstallUpdate);
        skipButton.Click += (_, _) => Respond(UpdateAvailableResult.SkipUpdate);
        remindButton.Click += (_, _) => Respond(UpdateAvailableResult.RemindMeLater);
        skipButton.IsEnabled = !isCritical;
        remindButton.IsEnabled = !isCritical;
        skipButton.Show(showSkip);
        remindButton.Show(showRemind);
        installButton.SetDefault();
        DialogButtons.LayOut(this, layout, installButton, skipButton, remindButton);

        // Escape puts the update off, as Remind Me Later does, or as closing does for a critical one.
        EscapeId = remindButton.IsEnabled && showRemind ? remindButton.Id : StandardId.None;
        Closing += (_, e) => {
            Respond(UpdateAvailableResult.None);
            e.Skip(false);
            Destroy();
        };

        Fit();
        MinSize = Size;
        CenterOnParent();
        installButton.SetFocus();
    }

    /// <summary>Closes the window without an answer, as NetSparkle does once it has one.</summary>
    public void CloseQuietly() {
        _responded = true;
        if (!IsDisposed) {
            Destroy();
        }
    }

    private void Respond(UpdateAvailableResult result) {
        if (_responded) {
            return;
        }

        _responded = true;
        Responded?.Invoke(result);
    }
}
