using System.Buffers.Binary;
using System.Drawing;
using System.Runtime.InteropServices;
using Oire.PlanCake.Notes;
using Oire.PlanCake.Rendering;
using Oire.PlanCake.Services;
using Oire.PlanCake.Utils;
using Serilog;
using WxKit;
using static Oire.PlanCake.Utils.Localization;
using App = Oire.PlanCake.Utils.Constants.App;
using SingleInstance = Oire.PlanCake.Utils.SingleInstance;
using Size = WxKit.Size;

namespace Oire.PlanCake.Ui;

/// <summary>
/// PlanCake's window: the document beside the list of its notes, a menu bar and a status bar.
/// </summary>
internal sealed partial class MainWindow: Frame {
    /// <summary>The narrowest the document gets, in logical pixels.</summary>
    private const int MinimumDocumentWidth = 200;

    /// <summary>The narrowest the notes list gets, in logical pixels.</summary>
    private const int MinimumListWidth = 150;

    /// <summary>The width of the notes list in a first window, in logical pixels.</summary>
    private const int DefaultListWidth = 316;

    private readonly Panel mainPanel;
    private readonly SplitterWindow splitContainer;
    private readonly DocumentView documentView;
    private readonly Panel notesPanel;
    private readonly StaticText notesLabel;
    private readonly NotesListView notesList;

    /// <summary>The page the document view shows, from the <c>web</c> folder.</summary>
    private const string PageFile = "index.html";

    /// <summary>The note markers from Settings, <c>[usernote]</c> … <c>[/usernote]</c> by default.</summary>
    private NoteMarkers _markers = Config.Notes.ToMarkers();

    /// <summary>Downloads the files File → Open from link and a link on the clipboard open.</summary>
    private static readonly MarkdownDownloader _downloader = new();

    private readonly StatusAnnouncer _announcer;

    private readonly string? _initialFile;

    /// <summary>The menu items whose enabled state depends on the window's state, and when they are enabled.</summary>
    private readonly List<(MenuItemSpec Item, Func<bool> IsEnabled)> _menuEnabledWhen = [];

    /// <summary>The menu items with a check mark, and when they are checked.</summary>
    private readonly List<(MenuItemSpec Item, Func<bool> IsChecked)> _menuCheckedWhen = [];

    /// <summary>The files visited in this window, for Back and Forward.</summary>
    private readonly NavigationHistory _history = new();

    /// <summary>The open file, or <see langword="null"/> before the first one is opened.</summary>
    private MarkdownFile? _file;

    /// <summary>Adds, edits and deletes the notes of <see cref="_file"/>, with undo and redo.</summary>
    private NoteActionRunner? _notes;

    /// <summary>The render the page shows (or is about to show).</summary>
    private RenderResult? _render;

    /// <summary>The file text <see cref="_render"/> was made from.</summary>
    private string _renderedText = String.Empty;

    /// <summary>A note text that could not be written because the file changed, kept for the retry.</summary>
    private NoteDraft? _draft;

    /// <summary>The number of <see cref="_render"/>; a page message about an older one is ignored.</summary>
    private int _generation;

    /// <summary>The block the user last interacted with, from <see cref="_render"/>.</summary>
    private BlockInfo? _position;

    /// <summary>
    /// The note the document is on (the page reported it, or the view went to it), from
    /// <see cref="_render"/>; <see langword="null"/> when the document is on a block. Notes → Edit
    /// note and Delete note act on it while the document has the focus.
    /// </summary>
    private RenderedNote? _currentNote;

    /// <summary>
    /// The <c>lang</c> of the open document (View → Document language); another file starts with
    /// the default from Settings again. English by default, and it never follows the interface language.
    /// </summary>
    private string _documentLanguage = Config.General.DefaultDocumentLanguage;

    /// <summary>Where the page puts the virtual cursor when it shows <see cref="_render"/>.</summary>
    private PageFocus? _pendingFocus;

    /// <summary>True once the page has loaded and can take messages.</summary>
    private bool _pageReady;

    /// <summary>
    /// True while a task toggle is asking or writing: a second toggle (a double-click) is ignored,
    /// and the render that follows the first one resets the check box anyway.
    /// </summary>
    private bool _togglingTask;

    /// <summary>
    /// Whether the notes list beside the document is shown here: View → Notes list and Settings
    /// save it, and it follows another window's save when this one is activated.
    /// </summary>
    private bool _showNotesList = Config.General.ShowNotesList;

    /// <summary>Picks the menu bar's keys (Alt+letter, Alt alone, F10) out of those pressed in the document.</summary>
    private readonly MenuKeys _menuKeys = new();

    /// <summary>The notes the rows of the list show, in the same order.</summary>
    private IReadOnlyList<RenderedNote> _listedNotes = [];

    /// <summary>The width of the notes list, kept while the list is hidden.</summary>
    private int _notesListWidth;

    /// <summary>Where the window is while it is neither maximized nor minimized.</summary>
    private Rect _normalBounds;

    /// <summary>True once the window has begun to close: nothing may touch its controls any more.</summary>
    private bool _closed;

    /// <summary>Watches <see cref="_file"/> for changes made outside PlanCake.</summary>
    private FileWatcher? _watcher;

    /// <summary>
    /// This window's claim on <see cref="_file"/>: a second attempt to open it activates this
    /// window.
    /// </summary>
    private SingleInstance? _instance;

    /// <summary>
    /// True while <see cref="_file"/> is gone from disk (deleted, or renamed or moved away): the
    /// view stays, but nothing can be written to the file and Reload is off until it is back.
    /// </summary>
    private bool _fileMissing;

    /// <summary>True while the window asks whether to reload a file changed outside PlanCake.</summary>
    private bool _askingReload;

    /// <summary>Cancels the download in progress, if any; one at a time.</summary>
    private CancellationTokenSource? _download;

    /// <summary>
    /// A message to announce once the page has loaded: said while a new page loads, it would be
    /// cut off by the screen reader starting on the new document.
    /// </summary>
    private string? _announceWhenReady;

    /// <summary>
    /// The update checks, created once the window is shown (NetSparkle's windows need the UI
    /// thread); <see langword="null"/> before that, and when they could not be set up.
    /// </summary>
    private UpdateService? _updateService;

    /// <summary>
    /// True while a file is read and rendered in the background (<see cref="WaitForOpening"/>): the
    /// window pumps messages then, and nothing may open another file or apply settings meanwhile.
    /// </summary>
    private bool _opening;

    /// <summary>A file larger than this shows <see cref="OpeningDialog"/> at once while it opens.</summary>
    private const long LargeFileSize = 1024 * 1024;

    /// <summary>How long opening a smaller file may take before <see cref="OpeningDialog"/> shows.</summary>
    private static readonly TimeSpan OpeningDialogDelay = TimeSpan.FromMilliseconds(500);

    /// <summary>True once <see cref="_updateService"/> has been set up (or found impossible).</summary>
    private bool _updatesInitialized;

    /// <summary>True while Help → Check for updates is checking: a second request is ignored.</summary>
    private bool _checkingUpdates;

    /// <summary>Makes the window, without showing it; <see cref="Open"/> does.</summary>
    /// <param name="initialFile">The file to open once the window is up, from the command line.</param>
    public MainWindow(string? initialFile = null) : base(null, App.Name) {
        Name = "MainWindow";
        TextDirection.Apply(this);
        MinSize = FromDip(new Size(500, 360));
        ClientSize = FromDip(new Size(1000, 700));

        // The .ico holds every size from 16 to 256 pixels, so the title bar and Alt+Tab each get
        // a sharp one; the exe's own icon (ApplicationIcon) is not what a window shows.
        Icons = LoadIcons();

        mainPanel = new Panel(this) { Name = "mainPanel" };
        splitContainer = new SplitterWindow(mainPanel, style: SplitterWindowStyle.LiveUpdate) {
            Name = "splitContainer",
            MinimumPaneSize = FromDip(Math.Min(MinimumDocumentWidth, MinimumListWidth)),

            // The document takes what the window gains or loses; the list keeps its width.
            SashGravity = 1.0,
        };
        documentView = new DocumentView(splitContainer);
        notesPanel = new Panel(splitContainer) { Name = "notesPanel" };
        notesLabel = new StaticText(notesPanel, String.Empty) { Name = "notesLabel" };
        notesList = new NotesListView(notesPanel);

        var notesLayout = new BoxSizer(Orientation.Vertical);
        notesLayout.Add(notesLabel, SizerFlags.Default.Border(Direction.All, FromDip(3)));
        notesLayout.Add(notesList, new SizerFlags(1).Expand());
        notesPanel.Sizer = notesLayout;

        var layout = new BoxSizer(Orientation.Vertical);
        layout.Add(splitContainer, new SizerFlags(1).Expand());
        mainPanel.Sizer = layout;

        _initialFile = initialFile;
        _announcer = new StatusAnnouncer(this, new LiveRegion(mainPanel));
        CreateStatusBar();

        // The menus have no help texts, and an empty one would take the last message away.
        StatusBarPane = -1;
        SetStatusText(_("Ready"));

        documentView.MessageReceived += OnPageMessage;
        documentView.AcceleratorKeyDown += OnDocumentAcceleratorKeyDown;
        documentView.AcceleratorKeyUp += OnDocumentAcceleratorKeyUp;
        documentView.TabbedOut += OnTabbedOutOfDocument;
        SetUpNotesList();
        MenuBar = BuildMenuSpec().CreateMenuBar();

        // Whichever menu opens, and before its items are read.
        MenuOpened += (_, e) => {
            e.Skip();
            RefreshMenuState();
        };
        CharHook += OnCharHook;
        Activated += OnActivated;
        Moved += OnMovedOrSized;
        SizeChanged += OnMovedOrSized;
        Closing += OnClosing;
        SetUpDragAndDrop();
    }

    /// <summary>Every size of the icon, for Windows to take the one it needs from.</summary>
    private static List<WxKit.Icon> LoadIcons() {
        var icons = new List<WxKit.Icon>();
        using var stream = typeof(MainWindow).Assembly.GetManifestResourceStream("PlanCake.ico");

        if (stream is null) {
            return icons;
        }

        WxKit.Image.AddIconHandler();

        // The number of images is in the header of an icon file.
        Span<byte> header = stackalloc byte[6];
        stream.ReadExactly(header);
        var count = BinaryPrimitives.ReadUInt16LittleEndian(header[4..]);

        for (var index = 0; index < count; index++) {
            stream.Position = 0;
            using var image = WxKit.Image.FromStream(stream, BitmapType.Icon, index);

            if (image is not null) {
                using var bitmap = new WxKit.Bitmap(image);
                icons.Add(WxKit.Icon.FromBitmap(bitmap));
            }
        }

        return icons;
    }

    /// <summary>
    /// True when the document view could not be started. The window closes itself in that case;
    /// <c>Program</c> reads this afterwards to choose the exit code.
    /// </summary>
    internal bool StartupFailed { get; private set; }

    /// <summary>
    /// Shows the window, starts the browser in it, opens the file from the command line, and sets
    /// up the update checks.
    /// </summary>
    public async void Open() {
        PlaceWindow();
        Show();
        InitializeUpdates();

        try {
            await documentView.InitializeAsync();
            documentView.ZoomFactor = Config.Window.Zoom / 100.0;
            documentView.Navigate(PageFile);
        } catch (Exception) when (_closed) {
            return;
        } catch (Exception ex) {
            Log.Error(ex, "Unable to start the document view");
            StartupFailed = true;
            DialogHelper.Show(
                _("Unable to start the document view: {0}", ex.Message),
                _("Error"),
                MessageIcon.Error
            );
            Close();

            return;
        }

        // Another window took the file between Program's check and this one: that window is in
        // front now, and this one, which has nothing to show, goes.
        if (!String.IsNullOrWhiteSpace(_initialFile)
            && LoadFileAs(_initialFile, position: null, recordHistory: true) == OpenOutcome.OpenElsewhere) {
            Close();
        }
    }

    /// <summary>
    /// Opens the window where the last one closed (<see cref="Config.SectionWindow"/>), moved onto a
    /// screen that is still there, maximized if it was, with the notes list as wide as it was. A
    /// first window fits the screen it opens on instead: its own size is taller than a
    /// 1080p screen at 150%, which hid the status bar behind the taskbar.
    /// </summary>
    private void PlaceWindow() {
        var saved = Config.Window;
        var workAreas = Display.All
            .OrderBy(display => display.IsPrimary ? 0 : 1)
            .Select(display => ToRectangle(display.WorkArea))
            .ToList();
        var bounds = WindowPlacement.Restore(
            new Rectangle(saved.Left, saved.Top, saved.Width, saved.Height),
            workAreas,
            new System.Drawing.Size(MinSize.Width, MinSize.Height)
        );

        if (bounds is { } restored) {
            Rect = new Rect(restored.X, restored.Y, restored.Width, restored.Height);
        } else {
            var workArea = ToRectangle((Display.FromPoint(Mouse.Position) ?? Display.Primary).WorkArea);
            var size = WindowPlacement.FirstRunSize(new System.Drawing.Size(Size.Width, Size.Height), workArea);
            Rect = new Rect(
                workArea.X + (workArea.Width - size.Width) / 2,
                workArea.Y + (workArea.Height - size.Height) / 2,
                size.Width,
                size.Height
            );
        }

        _normalBounds = Rect;
        Layout();

        // Laid out at its full width first: the splitter can then take any place it is given.
        if (WindowPlacement.SplitterDistance(
                PaneWidth, saved.NotesListWidth, FromDip(MinimumListWidth), FromDip(MinimumDocumentWidth)
            ) is { } distance) {
            _notesListWidth = PaneWidth - distance;

            if (IsNotesListVisible) {
                splitContainer.SashPosition = distance;
            }
        }

        if (bounds is not null && saved.Maximized) {
            IsMaximized = true;
        }
    }

    private static Rectangle ToRectangle(Rect rect) => new(rect.X, rect.Y, rect.Width, rect.Height);

    /// <summary>Remembers the window's normal bounds, for <see cref="SaveWindowPlacement"/>, and tells the browser.</summary>
    private void OnMovedOrSized(object? sender, NativeEventArgs e) {
        e.Skip();

        if (_closed) {
            return;
        }

        if (!IsMaximized && !IsMinimized) {
            _normalBounds = Rect;
        }

        documentView.NotifyMoved();
    }

    /// <summary>
    /// Saves where the window is for the next one (<see cref="PlaceWindow"/>): its normal bounds
    /// even while maximized or minimized, the notes list's width (the last one known while it is
    /// hidden) and the zoom.
    /// </summary>
    private void SaveWindowPlacement() {
        var normal = _normalBounds;
        var listWidth = IsNotesListVisible ? PaneWidth - splitContainer.SashPosition : Config.Window.NotesListWidth;
        var zoom = documentView.IsInitialized
            ? (int)Math.Round(documentView.ZoomFactor * 100)
            : Config.Window.Zoom;

        var window = new Config.SectionWindow {
            Left = normal.X,
            Top = normal.Y,
            Width = normal.Width,
            Height = normal.Height,
            Maximized = IsMaximized,
            NotesListWidth = listWidth,
            Zoom = zoom,
        };

        if (!Config.SaveWindow(window)) {
            Log.Warning("The window's size and place could not be saved");
        }
    }

    private static void ShowError(string message) =>
        DialogHelper.Show(message, _("Error"), MessageIcon.Error);

    private void FocusDocument() {
        if (documentView.IsInitialized) {
            documentView.FocusDocument();
        }
    }

    /// <summary>
    /// After a note action: back to the document, unless the user is working in the notes list,
    /// where the focus stays (a closed dialog has already given it back to the list).
    /// </summary>
    private void ReturnFocus() {
        if (!IsNotesListFocused) {
            FocusDocument();
        }
    }

    /// <summary>The window title: the open file's name, then the program's.</summary>
    private void UpdateTitle() =>
        Title = _file is null ? App.Name : _("{0} - {1}", Path.GetFileName(_file.Path), App.Name);

    /// <summary>
    /// Runs <paramref name="action"/> once the event being handled is over, unless the window has
    /// closed by then. Everything that may open a dialog or a menu from inside a WebView2 event
    /// goes through here: a nested message loop there re-enters the browser.
    /// </summary>
    private void Defer(Action action) => Application.TryPost(() => {
        if (!_closed) {
            action();
        }
    });

    private void OnClosing(object? sender, CloseEventArgs e) {
        // Lets the window go, once this returns.
        e.Skip();

        if (_closed) {
            return;
        }

        if (!StartupFailed) {
            SaveWindowPlacement();
        }

        _closed = true;
        _download?.Cancel();

        if (_watcher is { } watcher) {
            watcher.FileChanged -= OnWatchedFileChanged;
            watcher.Dispose();
            _watcher = null;
        }

        _instance?.Dispose();
        _instance = null;
        _updateService?.Dispose();
        _updateService = null;
        documentView.CloseBrowser();
    }

    private static class NativeMethods {
        /// <summary>False while a modal dialog this window owns is open.</summary>
        [DllImport("user32.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool IsWindowEnabled(IntPtr window);

        [DllImport("user32.dll", SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool PostMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);
    }
}
