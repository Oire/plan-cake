using Oire.PlanCake.Rendering;
using Oire.PlanCake.Utils;
using WxKit;
using static Oire.PlanCake.Utils.Localization;

namespace Oire.PlanCake.Ui;

internal sealed partial class MainWindow {
    /// <summary>True while the notes list is shown.</summary>
    private bool IsNotesListVisible => splitContainer.IsSplit;

    /// <summary>True while the notes list is shown and has the keyboard focus.</summary>
    private bool IsNotesListFocused => IsNotesListVisible && notesList.HasFocus;

    /// <summary>The width the document and the list share.</summary>
    private int PaneWidth => splitContainer.ClientSize.Width - splitContainer.SashSize;

    /// <summary>
    /// The columns Note, Lines and Block: the note first, filling the width the other two leave,
    /// with the whole note as the row's info tip.
    /// </summary>
    private void SetUpNotesList() {
        notesList.InfoTip = row => TextDirection.Embed(NotesListRow.TipText(_listedNotes[row]));
        LocalizeNotesList();

        notesList.ItemActivated += OnNotesListItemActivated;
        notesList.ContextMenu += OnNotesListContextMenu;
        splitContainer.SashPositionChanging += OnSashMoving;
        splitContainer.SashPositionResizing += OnSashMoving;

        _notesListWidth = FromDip(DefaultListWidth);

        if (_showNotesList) {
            splitContainer.SplitVertically(documentView, notesPanel, -_notesListWidth);
        } else {
            notesPanel.Hide();
            splitContainer.Initialize(documentView);
        }
    }

    /// <summary>
    /// Shows the list at the width it had, or hides it and gives the document the whole window.
    /// </summary>
    private void SplitPanes(bool show) {
        if (show == IsNotesListVisible) {
            return;
        }

        if (show) {
            notesPanel.Show();
            splitContainer.SplitVertically(documentView, notesPanel, -_notesListWidth);
        } else {
            _notesListWidth = PaneWidth - splitContainer.SashPosition;
            splitContainer.Unsplit(notesPanel);
        }
    }

    /// <summary>
    /// Keeps the document and the list at least as wide as each needs, whether the sash is dragged
    /// or the window sized: the splitter itself knows one minimum for both.
    /// </summary>
    private void OnSashMoving(object? sender, SplitterEventArgs e) {
        var most = PaneWidth - FromDip(MinimumListWidth);
        var least = FromDip(MinimumDocumentWidth);

        if (e.SashPosition >= 0 && most >= least) {
            e.SashPosition = Math.Clamp(e.SashPosition, least, most);
        }
    }

    /// <summary>
    /// The label over the list, its column headers and its name. Screen readers do not read a
    /// preceding label for a list view, so the list is named itself.
    /// </summary>
    private void LocalizeNotesList() {
        notesLabel.LabelText = _("Notes");
        notesList.SetHeaders(_("Note"), _("Lines"), _("Block"));
        notesList.SetAccessibleName(_("Notes"));
    }

    /// <summary>
    /// The context menu of the list; its items act on the selected note. Internal for the tests,
    /// which check its mnemonics in every catalog.
    /// </summary>
    internal static MenuSpec NotesListMenuSpec(Action editNote, Action deleteNote) {
        var spec = new MenuSpec();
        spec.AddItem(_("&Edit note..."), null, editNote);
        spec.AddItem(_("&Delete note"), null, deleteNote);

        return spec;
    }

    /// <summary>
    /// Opens the context menu of the list. A right-click selects the row under the pointer first;
    /// from the keyboard the menu opens at the selected row. Without a selected note there is none.
    /// </summary>
    private void OnNotesListContextMenu(object? sender, ContextMenuEventArgs e) {
        Point? anchor = null;

        // The keyboard gives no position.
        if (e.Position is { X: -1, Y: -1 }) {
            if (notesList.SelectedRow is >= 0 and var selected && notesList.TryGetItemRect(selected, out var bounds)) {
                anchor = new Point(bounds.X, bounds.Y + bounds.Height);
            }
        } else if (notesList.RowAt(notesList.ScreenToClient(e.Position)) is >= 0 and var row) {
            notesList.SelectRow(row);
        }

        if (SelectedListNote() is null) {
            return;
        }

        Defer(() => {
            using var menu = NotesListMenuSpec(EditSelectedNote, DeleteSelectedNote).CreateMenu();
            notesList.PopupMenu(menu, anchor);
        });
    }

    /// <summary>
    /// Shows the notes of <paramref name="render"/> in the list. The selection stays on the same
    /// note (<see cref="PositionRestorer.FindNote"/>), or goes to <paramref name="focused"/> when
    /// given. Rows that did not change are left alone, so a screen reader in the list hears nothing.
    /// </summary>
    private void FillNotesList(RenderResult render, RenderedNote? previous, RenderedNote? focused) {
        var startOfDocument = _("The start of the document");
        // Every cell keeps its own direction: a right-to-left interface would move the punctuation
        // of a note or an excerpt.
        var rows = render.Notes
            .Select(note => NotesListRow.From(note, startOfDocument).ToCells().Select(TextDirection.Embed).ToArray())
            .ToList();

        _listedNotes = render.Notes;
        var selected = notesList.SetRows(rows)
            ? focused ?? PositionRestorer.FindNote(previous, render.Notes)
            : focused;

        if (selected is not null && selected.Index < rows.Count) {
            notesList.SelectRow(selected.Index);
        }
    }

    /// <summary>
    /// Selects <paramref name="note"/> in the list without moving the focus, so the list follows
    /// the note the user acts on or moves to in the document. The page cannot see the JAWS
    /// virtual cursor, so merely reading past a note does not move the selection.
    /// </summary>
    private void SelectNoteInList(RenderedNote note) {
        if (note.Index < _listedNotes.Count && _listedNotes[note.Index] == note) {
            notesList.SelectRow(note.Index);
        }
    }

    /// <summary>The note selected in the list, from the current render, or <see langword="null"/>.</summary>
    private RenderedNote? SelectedListNote() =>
        notesList.SelectedRow is >= 0 and var row && row < _listedNotes.Count ? _listedNotes[row] : null;

    /// <summary>
    /// View → Notes list: shows or hides the list. A hidden list is skipped by F6. This is the
    /// setting Settings → Show the notes list holds, and is saved as such
    /// (<see cref="Config.SaveShowNotesList"/>, which reads the file again first, as View →
    /// Interface language does); other windows follow when they are activated. A failed save
    /// says so, and the list is shown or hidden here all the same.
    /// </summary>
    private void ToggleNotesList() {
        var show = !_showNotesList;
        var before = CurrentSettings();

        if (!Config.SaveShowNotesList(show)) {
            ShowError(_("The settings could not be saved. They apply until PlanCake is closed."));
        }

        ShowNotesList(show);

        // Whatever else the file read again changed applies too; the focus stays where it is.
        ApplySettings(before, returnFocus: false);
    }

    /// <summary>Shows or hides the notes list, and says so.</summary>
    private void ShowNotesList(bool show) {
        var hadFocus = IsNotesListFocused;
        _showNotesList = show;
        SplitPanes(show);

        if (hadFocus) {
            FocusDocument();
        }

        _announcer.Announce(_showNotesList ? _("Notes list shown") : _("Notes list hidden"));
    }

    /// <summary>
    /// View → Wider notes list / Narrower notes list: the keyboard's way to move the splitter,
    /// which is not a tab stop (Tab goes straight between the document and the list). Moves it a
    /// step (<see cref="PaneSplit"/>) and says the list's new share.
    /// </summary>
    private void ResizeNotesList(bool larger) {
        if (!IsNotesListVisible) {
            return;
        }

        var available = PaneWidth;
        var list = available - splitContainer.SashPosition;
        var size = PaneSplit.Resize(available, list, FromDip(MinimumListWidth), FromDip(MinimumDocumentWidth), larger);

        if (size != list) {
            splitContainer.SashPosition = available - size;
        }

        _announcer.Announce(_("Notes list {0}%", PaneSplit.Percent(available, size)));
    }

    /// <summary>F6: from the document to the notes list and back; to the document while the list is hidden.</summary>
    private void SwitchPane() {
        if (!IsNotesListVisible || IsNotesListFocused) {
            FocusDocument();
            return;
        }

        // A list with nothing selected says nothing when it gets the focus.
        if (_listedNotes.Count > 0 && notesList.SelectedRow < 0) {
            notesList.SelectRow(0);
        }

        notesList.SetFocus();

        if (_listedNotes.Count == 0) {
            _announcer.Announce(_("No notes"));
        }
    }

    /// <summary>F9 / Shift+F9 in the list: the next or previous row.</summary>
    private void MoveListSelection(bool forward) {
        var count = _listedNotes.Count;
        var current = notesList.SelectedRow;
        var next = current < 0
            ? (forward ? 0 : count - 1)
            : current + (forward ? 1 : -1);

        if (next < 0 || next >= count) {
            _announcer.Announce(_("No more notes"));
            return;
        }

        notesList.SelectRow(next);
    }

    /// <summary>Enter (or a double-click) on a row: the note in the document, with the focus.</summary>
    private void OnNotesListItemActivated(object? sender, ListEventArgs e) {
        if (SelectedListNote() is { } note) {
            Defer(() => JumpToNote(note));
        }
    }

    private void JumpToNote(RenderedNote note) {
        if (!_pageReady || _render is null || !_render.Notes.Contains(note)) {
            return;
        }

        _position = note.Block ?? _position;
        _currentNote = note;
        documentView.PostMessage(new FocusNoteMessage(note.Index));
        FocusDocument();
    }

    private void EditSelectedNote() {
        if (SelectedListNote() is { } note) {
            EditNote(CurrentTarget(note), note);
        }
    }

    private void DeleteSelectedNote() {
        if (SelectedListNote() is { } note) {
            DeleteNote(CurrentTarget(note), note);
        }
    }
}
