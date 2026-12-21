using Oire.PlanCake.Utils;
using Oire.PlanCake.Utils.Enums;
using Serilog;
using WxKit;
using static Oire.PlanCake.Utils.Localization;

namespace Oire.PlanCake.Ui;

/// <summary>What the note dialog is for.</summary>
internal enum NoteDialogMode {
    Add,
    Edit,
}

/// <summary>What a key pressed in the note text box does.</summary>
internal enum NoteKeyAction {
    /// <summary>The text box handles the key as usual.</summary>
    None,

    /// <summary>The note is saved (the dialog closes with OK).</summary>
    Save,

    /// <summary>A line break is inserted.</summary>
    NewLine,
}

/// <summary>
/// Asks for the text of a note to add or edit, showing which block it goes on. The text is
/// checked before the dialog closes, so a text that cannot be written keeps the dialog open.
/// </summary>
internal sealed class NoteDialog: Dialog {
    private readonly StaticText excerptLabel;
    private readonly TextCtrl noteTextBox;
    private readonly Button okButton;
    private readonly LiveRegion _liveRegion;
    private readonly Func<string, string?> _validate;
    private readonly NoteEnterAction _enterAction;

    /// <param name="parent">The window the dialog opens over.</param>
    /// <param name="mode">Adding a note or editing one: sets the title.</param>
    /// <param name="excerpt">The start of the block the note is on, shown after "Note on:".</param>
    /// <param name="text">The text the box starts with: the note being edited, or a kept draft.</param>
    /// <param name="validate">Why a text cannot be written, or <see langword="null"/> when it can.</param>
    /// <param name="enterAction">What Enter does in the text box; Ctrl+Enter does the other.</param>
    public NoteDialog(
        Window? parent,
        NoteDialogMode mode,
        string excerpt,
        string text,
        Func<string, string?> validate,
        NoteEnterAction enterAction
    ) : base(
        parent,
        mode == NoteDialogMode.Edit ? _("Edit note") : _("Add note"),
        style: DialogStyle.Default | DialogStyle.ResizeBorder
    ) {
        ArgumentNullException.ThrowIfNull(excerpt);
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(validate);

        TextDirection.Apply(this);
        _validate = validate;
        _enterAction = enterAction;

        var noteOnLabel = new StaticText(this, _("Note on:")) { Name = "noteOnLabel" };
        excerptLabel = new StaticText(this, String.Empty) {
            Name = "excerptLabel",
            LabelText = TextDirection.Embed(excerpt),
        };
        excerptLabel.Wrap(FromDip(400));
        var noteLabel = new StaticText(this, _("&Note:")) { Name = "noteLabel" };
        noteTextBox = new TextCtrl(this, text, style: TextCtrlStyle.MultiLine) { Name = "noteTextBox" };
        okButton = new Button(this, _("&OK"), StandardId.Ok) { Name = "okButton" };
        var cancelButton = new Button(this, _("&Cancel"), StandardId.Cancel) { Name = "cancelButton" };
        okButton.SetDefault();
        _liveRegion = new LiveRegion(this);

        var block = new BoxSizer(Orientation.Horizontal);
        block.Add(noteOnLabel, SizerFlags.Default.Border(Direction.Right, FromDip(6)));
        block.Add(excerptLabel, new SizerFlags(1));

        var layout = new BoxSizer(Orientation.Vertical);
        layout.Add(block, SizerFlags.Default.Expand().Border(Direction.Bottom, FromDip(6)));
        layout.Add(noteLabel, SizerFlags.Default.Border(Direction.Bottom, FromDip(3)));
        layout.Add(noteTextBox, new SizerFlags(1).Expand());
        DialogButtons.LayOut(this, layout, okButton, cancelButton);

        MinSize = FromDip(new Size(360, 220));
        ClientSize = FromDip(new Size(520, 260));
        CenterOnParent();

        noteTextBox.TextChanged += (_, _) => UpdateOkButton();
        okButton.Click += OnOkClick;
        CharHook += OnCharHook;
        UpdateOkButton();
        noteTextBox.SetInsertionPointEnd();
        noteTextBox.SetFocus();
    }

    /// <summary>The text the user typed, as typed.</summary>
    public string NoteText => noteTextBox.Value;

    /// <summary>
    /// What <paramref name="keyData"/> does in the note text box with
    /// <paramref name="enterAction"/>.
    /// </summary>
    internal static NoteKeyAction KeyAction(Keys keyData, NoteEnterAction enterAction) => keyData switch {
        Keys.Enter => enterAction == NoteEnterAction.Save ? NoteKeyAction.Save : NoteKeyAction.NewLine,
        Keys.Control | Keys.Enter => enterAction == NoteEnterAction.Save ? NoteKeyAction.NewLine : NoteKeyAction.Save,
        _ => NoteKeyAction.None,
    };

    /// <summary>The keys of the text box that are the dialog's, before the box sees them.</summary>
    private void OnCharHook(object? sender, KeyEventArgs e) {
        switch (noteTextBox.HasFocus ? KeyAction(KeyData.Of(e), _enterAction) : NoteKeyAction.None) {
            case NoteKeyAction.Save when okButton.IsEnabled:
                Save();
                break;
            case NoteKeyAction.Save:
                // OK is off while the box is empty; say why the key did nothing.
                _liveRegion.Announce(_("Type a note first."));
                break;
            case NoteKeyAction.NewLine:
                noteTextBox.WriteText("\n");
                break;
            default:
                e.Skip();
                break;
        }
    }

    private void OnOkClick(object? sender, CommandEventArgs e) => Save();

    /// <summary>Closes the dialog with OK, unless the text cannot be written: then it says why.</summary>
    private void Save() {
        if (_validate(NoteText) is { } error) {
            Log.Debug("Note text rejected: {Error}", error);
            DialogHelper.Show(error, _("The note cannot be saved"), MessageIcon.Warning);
            noteTextBox.SetFocus();

            return;
        }

        EndModal(StandardId.Ok);
    }

    private void UpdateOkButton() => okButton.IsEnabled = !String.IsNullOrWhiteSpace(NoteText);
}
