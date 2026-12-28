using Oire.PlanCake.Utils;
using WxKit;
using static Oire.PlanCake.Utils.Localization;

namespace Oire.PlanCake.Ui;

/// <summary>One row of the keyboard shortcuts dialog.</summary>
/// <param name="Command">What the keys do.</param>
/// <param name="Shortcut">The keys, several separated by commas.</param>
internal sealed record ShortcutRow(string Command, string Shortcut);

/// <summary>
/// Help → Keyboard shortcuts: every shortcut PlanCake has, in one list. The host shortcuts come
/// from <see cref="HostCommands"/>, the same table that runs them, so the list cannot drift from
/// what the keys do; the keys that belong to the document and the notes list, which no menu
/// shows, are listed after them.
/// </summary>
internal sealed class ShortcutsDialog: Dialog {
    /// <param name="parent">The window the dialog opens over.</param>
    /// <param name="rows">The rows to show, from <see cref="BuildRows"/>.</param>
    public ShortcutsDialog(Window? parent, IReadOnlyList<ShortcutRow> rows)
        : base(parent, _("Keyboard shortcuts"), style: DialogStyle.Default | DialogStyle.ResizeBorder) {
        ArgumentNullException.ThrowIfNull(rows);
        TextDirection.Apply(this);

        var shortcutsLabel = new StaticText(this, _("Keyboard shortcuts")) { Name = "shortcutsLabel" };
        var shortcutsList = new ListCtrl(this, style: ListCtrlStyle.Report | ListCtrlStyle.SingleSelection) {
            Name = "shortcutsList",
        };
        shortcutsList.AppendColumn(_("Command"), width: FromDip(420));
        shortcutsList.AppendColumn(_("Shortcut"), width: FromDip(180));

        // A list view is not named by the label before it: it is named itself (see CLAUDE.md).
        shortcutsList.SetAccessibleName(_("Keyboard shortcuts"));

        for (var row = 0; row < rows.Count; row++) {
            shortcutsList.InsertItem(row, rows[row].Command);
            shortcutsList.SetItem(row, 1, rows[row].Shortcut);
        }

        var closeButton = new Button(this, _("&Close"), StandardId.Cancel) { Name = "closeButton" };

        var layout = new BoxSizer(Orientation.Vertical);
        layout.Add(shortcutsLabel, SizerFlags.Default.Border(Direction.All, FromDip(3)));
        layout.Add(shortcutsList, new SizerFlags(1).Expand());
        DialogButtons.LayOut(this, layout, closeButton);

        MinSize = FromDip(new Size(400, 300));
        ClientSize = FromDip(new Size(640, 480));
        CenterOnParent();

        // A list with nothing selected says nothing when it gets the focus.
        if (rows.Count > 0) {
            const ListItemState Current = ListItemState.Selected | ListItemState.Focused;
            shortcutsList.SetItemState(0, Current, Current);
        }

        shortcutsList.SetFocus();
    }

    /// <summary>
    /// Every shortcut: the host commands with all their keys, then the keys of the
    /// document and of the notes list, then Exit.
    /// </summary>
    internal static IReadOnlyList<ShortcutRow> BuildRows() {
        var rows = HostCommands.Shortcuts()
            .Select(entry => new ShortcutRow(
                HostCommands.DisplayName(entry.Command),
                String.Join(", ", entry.Keys.Select(HostCommands.KeyText))
            ))
            .ToList();

        var enter = HostCommands.KeyText(Keys.Enter);
        var menuKeys = String.Join(", ", HostCommands.KeyText(Keys.Apps), HostCommands.KeyText(Keys.Shift | Keys.F10));

        rows.Add(new ShortcutRow(_("In the document: add a note after a block, or edit a note"), enter));
        rows.Add(new ShortcutRow(_("In the document: menu of a block or a note"), menuKeys));
        rows.Add(new ShortcutRow(
            _("In the document: check or uncheck a task"),
            String.Join(", ", HostCommands.KeyText(Keys.Space), enter)
        ));
        rows.Add(new ShortcutRow(_("In the notes list: go to the note in the document"), enter));
        rows.Add(new ShortcutRow(_("In the notes list: delete the note"), HostCommands.KeyText(Keys.Delete)));
        rows.Add(new ShortcutRow(_("In the notes list: menu of the note"), menuKeys));
        rows.Add(new ShortcutRow(_("Exit"), HostCommands.KeyText(Keys.Alt | Keys.F4)));

        return rows;
    }
}
