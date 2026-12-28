using System.Runtime.InteropServices;
using WxKit;

namespace Oire.PlanCake.Ui;

/// <summary>
/// The notes list: a report list whose first column fills the width the other columns leave, and
/// whose rows show an info tip (the whole note) when the pointer rests on them. A Win32 list view
/// can only fill its last column, so the first one is sized here whenever the list's width changes.
/// </summary>
internal sealed class NotesListView: ListCtrl {
    /// <summary>The narrowest the first column gets, in logical pixels, however narrow the list.</summary>
    private const int MinimumFillWidth = 80;

    /// <summary>The widths the columns start with, in logical pixels: the note, its lines, its block.</summary>
    private static readonly int[] _columnWidths = [200, 60, 120];

    private IReadOnlyList<IReadOnlyList<string>> _rows = [];

    /// <summary>The row whose info tip is set, -1 for none.</summary>
    private int _tipRow = -1;

    public NotesListView(Window parent) : base(parent, style: ListCtrlStyle.Report | ListCtrlStyle.SingleSelection) {
        Name = "notesList";

        foreach (var width in _columnWidths) {
            AppendColumn(String.Empty, width: FromDip(width));
        }

        SizeChanged += (_, e) => {
            e.Skip();
            FitFirstColumn();
        };
        MouseMoved += (_, e) => {
            e.Skip();
            ShowTipOf(RowAt(e.Position));
        };
    }

    /// <summary>The cells of every row.</summary>
    public IReadOnlyList<IReadOnlyList<string>> Rows => _rows;

    /// <summary>The text of the info tip of a row, or <see langword="null"/> for none.</summary>
    public Func<int, string?>? InfoTip { get; set; }

    /// <summary>The selected row, -1 for none.</summary>
    public int SelectedRow => GetNextItem(-1, ListNextItem.All, ListItemState.Selected);

    /// <summary>
    /// Turns the list around for another interface language. The column headers are a window of
    /// their own inside it, which took their direction when the list was made: left alone, they
    /// would run against the rows and name the wrong columns.
    /// </summary>
    public void SetDirection(LayoutDirection direction) {
        LayoutDirection = direction;

        var header = NativeMethods.SendMessage(NativeHandle, LVM_GETHEADER, IntPtr.Zero, IntPtr.Zero);
        var style = NativeMethods.GetWindowLongPtr(header, GWL_EXSTYLE) & ~(nint)WS_EX_LAYOUTRTL;

        if (direction == LayoutDirection.RightToLeft) {
            style |= WS_EX_LAYOUTRTL;
        }

        NativeMethods.SetWindowLongPtr(header, GWL_EXSTYLE, style);
        NativeMethods.InvalidateRect(header, IntPtr.Zero, erase: true);
        Refresh();
    }

    /// <summary>Whether the column headers run right to left; for the tests.</summary>
    internal bool AreHeadersRightToLeft {
        get {
            var header = NativeMethods.SendMessage(NativeHandle, LVM_GETHEADER, IntPtr.Zero, IntPtr.Zero);

            return (NativeMethods.GetWindowLongPtr(header, GWL_EXSTYLE) & WS_EX_LAYOUTRTL) != 0;
        }
    }

    /// <summary>Sets the column headers.</summary>
    public void SetHeaders(params string[] headers) {
        ArgumentNullException.ThrowIfNull(headers);

        for (var column = 0; column < headers.Length; column++) {
            using var header = new ListItem { Text = headers[column] };
            SetColumn(column, header);
        }
    }

    /// <summary>
    /// Shows <paramref name="rows"/>. Rows that did not change are left alone, so a screen reader
    /// in the list hears nothing.
    /// </summary>
    /// <returns>False when the list already showed these rows, and so kept its selection.</returns>
    public bool SetRows(IReadOnlyList<IReadOnlyList<string>> rows) {
        ArgumentNullException.ThrowIfNull(rows);

        if (rows.Count == _rows.Count && rows.Zip(_rows).All(pair => pair.First.SequenceEqual(pair.Second))) {
            return false;
        }

        _rows = rows;
        ShowTipOf(-1);
        Freeze();

        try {
            DeleteAllItems();

            for (var row = 0; row < rows.Count; row++) {
                InsertItem(row, rows[row][0]);

                for (var column = 1; column < rows[row].Count; column++) {
                    SetItem(row, column, rows[row][column]);
                }
            }
        } finally {
            Thaw();
        }

        // Rows added or removed may show or hide the scroll bar.
        FitFirstColumn();

        return true;
    }

    /// <summary>Selects <paramref name="row"/> alone, gives it the list's focus rectangle and scrolls to it.</summary>
    public void SelectRow(int row) {
        const ListItemState Current = ListItemState.Selected | ListItemState.Focused;

        if (GetItemState(row, Current) == Current) {
            return;
        }

        SetItemState(row, Current, Current);
        EnsureVisible(row);
    }

    /// <summary>The row at <paramref name="point"/>, in client coordinates; -1 when there is none.</summary>
    public int RowAt(Point point) {
        for (var row = Math.Max(0, TopItem); row < ItemCount; row++) {
            if (!TryGetItemRect(row, out var bounds) || bounds.Y > point.Y) {
                break;
            }

            if (point.Y < bounds.Y + bounds.Height) {
                return point.X >= bounds.X && point.X < bounds.X + bounds.Width ? row : -1;
            }
        }

        return -1;
    }

    /// <summary>
    /// Gives the first column the width the others leave in the list's client area (without its
    /// vertical scroll bar), and at least <see cref="MinimumFillWidth"/>.
    /// </summary>
    private void FitFirstColumn() {
        if (ColumnCount < _columnWidths.Length) {
            return;
        }

        var others = 0;

        for (var column = 1; column < _columnWidths.Length; column++) {
            others += GetColumnWidth(column);
        }

        var width = Math.Max(FromDip(MinimumFillWidth), ClientSize.Width - others);

        if (GetColumnWidth(0) != width) {
            SetColumnWidth(0, width);
        }
    }

    private void ShowTipOf(int row) {
        if (row == _tipRow) {
            return;
        }

        _tipRow = row;
        ToolTipText = row < 0 ? String.Empty : InfoTip?.Invoke(row) ?? String.Empty;
    }

    private const uint LVM_GETHEADER = 0x101F;
    private const int GWL_EXSTYLE = -20;
    private const int WS_EX_LAYOUTRTL = 0x00400000;

    private static class NativeMethods {
        [DllImport("user32.dll", EntryPoint = "SendMessageW")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        public static extern IntPtr SendMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        public static extern IntPtr GetWindowLongPtr(IntPtr window, int index);

        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        public static extern IntPtr SetWindowLongPtr(IntPtr window, int index, IntPtr value);

        [DllImport("user32.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool InvalidateRect(
            IntPtr window, IntPtr rectangle, [MarshalAs(UnmanagedType.Bool)] bool erase
        );
    }
}
