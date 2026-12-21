using WxKit;

namespace Oire.PlanCake.Ui;

/// <summary>
/// The row of buttons at the bottom of every dialog, laid out one way everywhere: together at the
/// end of the line (bottom right; bottom left in a right-to-left interface, where the dialog
/// mirrors itself), the button that commits first and Cancel or Close last, in tab order too,
/// each at least <see cref="MinimumWidth"/> wide.
/// </summary>
internal static class DialogButtons {
    /// <summary>The narrowest a dialog button gets, in logical pixels.</summary>
    public const int MinimumWidth = 88;

    /// <summary>The space around the contents of a dialog, in logical pixels.</summary>
    public const int DialogBorder = 12;

    /// <summary>
    /// Lays out <paramref name="dialog"/>: its <paramref name="contents"/>, then a row of
    /// <paramref name="buttons"/> in the order given, with a border around both. Make the buttons
    /// in that order too, and after the contents: the tab order is the order controls are made in.
    /// </summary>
    public static void LayOut(Dialog dialog, Sizer contents, params Button[] buttons) {
        ArgumentNullException.ThrowIfNull(dialog);
        ArgumentNullException.ThrowIfNull(buttons);

        var row = new BoxSizer(Orientation.Horizontal);
        row.AddStretchSpacer();

        foreach (var button in buttons) {
            // A minimum size replaces the size the text needs, so a longer text sets its own.
            button.MinSize = new Size(Math.Max(button.BestSize.Width, dialog.FromDip(MinimumWidth)), -1);
            row.Add(button, SizerFlags.Default.Border(Direction.Left, dialog.FromDip(6)));
        }

        var layout = new BoxSizer(Orientation.Vertical);
        layout.Add(contents, new SizerFlags(1).Expand());
        layout.Add(row, SizerFlags.Default.Expand().Border(Direction.Top, dialog.FromDip(8)));

        var border = new BoxSizer(Orientation.Vertical);
        border.Add(layout, new SizerFlags(1).Expand().Border(Direction.All, dialog.FromDip(DialogBorder)));
        dialog.Sizer = border;
    }
}
