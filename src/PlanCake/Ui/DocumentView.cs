using System.Drawing;
using System.Runtime.InteropServices;
using System.Text.Json;
using Microsoft.Web.WebView2.Core;
using Oire.PlanCake.Utils;
using Serilog;
using WxKit;
using App = Oire.PlanCake.Utils.Constants.App;
using Point = System.Drawing.Point;
using Size = System.Drawing.Size;

namespace Oire.PlanCake.Ui;

/// <summary>A message the page sent through <c>chrome.webview.postMessage</c>.</summary>
/// <param name="type">The message's <c>type</c> property.</param>
/// <param name="message">The whole message, <c>type</c> included.</param>
/// <param name="files">
/// The paths of the files the page passed along with the message
/// (<c>postMessageWithAdditionalObjects</c>, used for files dropped on the page).
/// </param>
internal sealed class PageMessageEventArgs(string type, JsonElement message, IReadOnlyList<string> files): EventArgs {
    public string Type { get; } = type;
    public JsonElement Message { get; } = message;
    public IReadOnlyList<string> Files { get; } = files;
}

/// <summary>An accelerator key pressed or released while the document has the focus.</summary>
/// <param name="keyData">The key with the modifiers held down.</param>
internal sealed class DocumentKeyEventArgs(Keys keyData): EventArgs {
    public Keys KeyData { get; } = keyData;

    /// <summary>Set it to keep the key from the page.</summary>
    public bool Handled { get; set; }
}

/// <summary>
/// Hosts the WebView2 that shows the rendered document, and carries JSON messages between the
/// host and the page. It never decides to stop the application: a failure to start the browser
/// comes out of <see cref="InitializeAsync()"/> as an exception for the caller to handle.
/// </summary>
/// <remarks>
/// A panel that fills itself with a <see cref="CoreWebView2Controller"/>, rather than WxKit's own
/// web view, which gives no access to what the document's lockdown and its keys need: the virtual
/// host, frame navigations, new windows, accelerator keys and the files of a drop.
/// </remarks>
internal sealed class DocumentView: Panel {
    /// <summary>
    /// Virtual host name the <c>web</c> folder is served from. <c>.plancake</c> is not a real
    /// top-level domain, so the name can never collide with a site on the internet.
    /// </summary>
    public const string HostName = "app.plancake";

    public static readonly Uri BaseUri = new($"https://{HostName}/");

    /// <summary>The smallest zoom factor, 50%.</summary>
    public const double MinZoom = 0.5;

    /// <summary>The largest zoom factor, 300%.</summary>
    public const double MaxZoom = 3.0;

    private CoreWebView2Controller? _controller;

    /// <summary>
    /// How the browser takes the focus the panel is given: at the page's first or last element
    /// after Tab or Shift+Tab, else where it was.
    /// </summary>
    private CoreWebView2MoveFocusReason _focusReason = CoreWebView2MoveFocusReason.Programmatic;

    private bool _closed;

    /// <summary>
    /// The one navigation the view may make: the page <see cref="Navigate"/> asked for. Every
    /// other navigation (a link, a form, a <c>meta refresh</c> in a plan's raw HTML) is canceled.
    /// </summary>
    private readonly NavigationGate _navigation = new();

    /// <summary>
    /// Raised on the UI thread for every message the page posts. Do not open a dialog, a
    /// message box or a menu directly in a handler: defer it with <see cref="Application.Post"/>, because a
    /// nested message loop inside a WebView2 event re-enters the browser.
    /// </summary>
    public event EventHandler<PageMessageEventArgs>? MessageReceived;

    /// <summary>
    /// Raised for an accelerator key (a key with Ctrl or Alt, a function key, Esc) pressed while
    /// the document has focus. Such a key never reaches the host's message loop: only the browser
    /// reports it. Set <see cref="DocumentKeyEventArgs.Handled"/> to keep the key from the page.
    /// The browser process waits while handlers run, so a handler must return at once and defer
    /// the actual work with <see cref="Application.Post"/>.
    /// </summary>
    public event EventHandler<DocumentKeyEventArgs>? AcceleratorKeyDown;

    /// <summary>
    /// Raised when an accelerator key (see <see cref="AcceleratorKeyDown"/>) is released while the
    /// document has focus; Alt released alone is how the window tells a bare Alt, which enters
    /// the menu bar. The same rules as for <see cref="AcceleratorKeyDown"/> apply.
    /// </summary>
    public event EventHandler<DocumentKeyEventArgs>? AcceleratorKeyUp;

    /// <summary>
    /// Raised when Tab leaves the page after its last element, or Shift+Tab before its first;
    /// the argument is true for Tab. The handler moves the focus on.
    /// </summary>
    public event EventHandler<bool>? TabbedOut;

    public DocumentView(Window parent) : base(parent, style: WindowStyle.None) {
        Name = "documentView";

        // The page has a direction of its own, and its coordinates always run from the left.
        LayoutDirection = LayoutDirection.LeftToRight;
        SizeChanged += (_, e) => {
            e.Skip();
            FitBrowser();
        };
        GotFocus += (_, e) => {
            e.Skip();
            _controller?.MoveFocus(_focusReason);
        };
        Destroying += (_, _) => CloseBrowser();
    }

    /// <summary>True once <see cref="InitializeAsync()"/> has completed.</summary>
    public bool IsInitialized => Core is not null;

    /// <summary>The browser, once it has started. The lockdown tests read what the page did through it.</summary>
    internal CoreWebView2? Core => _controller?.CoreWebView2;

    /// <summary>
    /// Starts the browser: its user data folder in <see cref="App.WebView2DataFolder"/> (the
    /// install folder is not writable), the <c>web</c> folder mapped to <see cref="BaseUri"/>, and the
    /// browser's own context menus, accelerator keys, status bar and (in Release) dev tools off.
    /// </summary>
    public Task InitializeAsync() => InitializeAsync(App.WebView2DataFolder);

    /// <inheritdoc cref="InitializeAsync()"/>
    /// <param name="userDataFolder">The browser's user data folder; the tests give it one of its own.</param>
    internal async Task InitializeAsync(string userDataFolder) {
        var environment = await CoreWebView2Environment.CreateAsync(
            browserExecutableFolder: null,
            userDataFolder: userDataFolder
        );
        var controller = await environment.CreateCoreWebView2ControllerAsync(NativeHandle);

        if (_closed) {
            controller.Close();
            throw new OperationCanceledException("The window closed before the browser started.");
        }

        _controller = controller;
        FitBrowser();
        controller.IsVisible = true;
        controller.AcceleratorKeyPressed += OnAcceleratorKeyPressed;
        controller.MoveFocusRequested += OnMoveFocusRequested;

        var core = controller.CoreWebView2;
        core.SetVirtualHostNameToFolderMapping(
            HostName,
            App.WebFolder,
            CoreWebView2HostResourceAccessKind.DenyCors
        );

        var settings = core.Settings;
        settings.AreDefaultContextMenusEnabled = false;
        settings.AreBrowserAcceleratorKeysEnabled = false;
        settings.IsStatusBarEnabled = false;
        settings.IsWebMessageEnabled = true;
#if DEBUG
        settings.AreDevToolsEnabled = true;
#else
        settings.AreDevToolsEnabled = false;
#endif

        core.WebMessageReceived += OnWebMessageReceived;
        core.NavigationStarting += OnNavigationStarting;
        core.FrameNavigationStarting += OnFrameNavigationStarting;
        core.NewWindowRequested += OnNewWindowRequested;

        Log.Information(
            "WebView2 started: browser={Version} userData={Folder}",
            environment.BrowserVersionString, userDataFolder
        );
    }

    /// <summary>
    /// Loads a page from the <c>web</c> folder, such as <c>index.html</c>. This is the only
    /// navigation the view allows; links in the document are handed to the host instead.
    /// </summary>
    public void Navigate(string page) {
        EnsureInitialized();
        var uri = new Uri(BaseUri, page).AbsoluteUri;
        _navigation.Allow(uri);
        Core!.Navigate(uri);
    }

    /// <summary>
    /// Sends <paramref name="message"/> to the page as JSON (see
    /// <see cref="PageMessages.Serialize"/>).
    /// </summary>
    public void PostMessage(object message) {
        EnsureInitialized();
        Core!.PostWebMessageAsJson(PageMessages.Serialize(message));
    }

    /// <summary>The document's zoom factor, 1.0 being 100%.</summary>
    public double ZoomFactor {
        get => _controller?.ZoomFactor ?? 1.0;
        set {
            EnsureInitialized();
            _controller!.ZoomFactor = Math.Clamp(value, MinZoom, MaxZoom);
        }
    }

    /// <summary>
    /// Tells the browser its window has moved on the screen, so what it shows in windows of its
    /// own (the list of a combo box) opens in the right place.
    /// </summary>
    public void NotifyMoved() {
        if (!_closed) {
            _controller?.NotifyParentWindowPositionChanged();
        }
    }

    /// <summary>
    /// The zoom factor one step (10%) in <paramref name="direction"/> from <paramref name="current"/>
    /// (1 in, -1 out), on the 10% grid and within <see cref="MinZoom"/>–<see cref="MaxZoom"/>;
    /// 0 resets it to 100%.
    /// </summary>
    internal static double StepZoom(double current, int direction) {
        if (direction == 0) {
            return 1.0;
        }

        var tenths = Math.Round(current * 10) + Math.Sign(direction);

        return Math.Clamp(tenths / 10, MinZoom, MaxZoom);
    }

    /// <summary>
    /// Where a context menu for a page element opens, in client coordinates of the view: below
    /// the element's left edge, or at its top when its bottom is out of sight, kept inside the view.
    /// </summary>
    /// <param name="cssRect">The element's client rectangle as the page reports it, in CSS pixels.</param>
    /// <param name="scale">
    /// The page's <c>devicePixelRatio</c>, which already includes the zoom factor: CSS pixels times
    /// it are the view's pixels.
    /// </param>
    /// <param name="clientSize">The size of the view.</param>
    internal static Point MenuAnchor(RectangleF cssRect, double scale, Size clientSize) {
        if (!Double.IsFinite(scale) || scale <= 0) {
            scale = 1;
        }

        var left = cssRect.Left * scale;
        var top = cssRect.Top * scale;
        var bottom = cssRect.Bottom * scale;
        var y = bottom >= 0 && bottom < clientSize.Height ? bottom : top;

        return new Point(
            (int)Math.Round(Math.Clamp(left, 0, Math.Max(0, clientSize.Width - 1))),
            (int)Math.Round(Math.Clamp(y, 0, Math.Max(0, clientSize.Height - 1)))
        );
    }

    /// <summary>
    /// Moves keyboard focus into the document, where the screen reader can read it. Does nothing
    /// when the document already has it: focusing the control again takes the focus from the
    /// browser's own window and hands it back, and a screen reader that sees the document lose and
    /// regain the focus while the page replaces its content keeps its old place in the virtual
    /// buffer instead of following the page's focus (<c>docs/jaws-spike.md</c>, "A followed link
    /// landed at the end of the new file").
    /// </summary>
    public void FocusDocument() {
        if (!BrowserHasFocus) {
            Focus(CoreWebView2MoveFocusReason.Programmatic);
        }
    }

    /// <summary>
    /// Moves keyboard focus into the document the way Tab (<paramref name="forward"/>) or
    /// Shift+Tab would from the control before or after it: to the page's first or last
    /// focusable element, or to the page itself when it has none. Used by the window for Tab and
    /// Shift+Tab out of the notes list, which the list cannot pass on beyond its own panel.
    /// </summary>
    public void EnterByTab(bool forward) =>
        Focus(forward ? CoreWebView2MoveFocusReason.Next : CoreWebView2MoveFocusReason.Previous);

    /// <summary>True while a window of the browser has the keyboard focus.</summary>
    private bool BrowserHasFocus => NativeMethods.IsChild(NativeHandle, NativeMethods.GetFocus());

    /// <summary>
    /// Gives the panel the focus, which passes it on to the browser. The panel gets it even when
    /// the browser has it: the window then knows where the focus was when it is activated again.
    /// </summary>
    private void Focus(CoreWebView2MoveFocusReason reason) {
        _focusReason = reason;

        try {
            if (HasFocus) {
                _controller?.MoveFocus(reason);
            } else {
                SetFocus();
            }
        } finally {
            _focusReason = CoreWebView2MoveFocusReason.Programmatic;
        }
    }

    private void FitBrowser() {
        if (_controller is null || _closed) {
            return;
        }

        var size = ClientSize;
        _controller.Bounds = new Rectangle(0, 0, size.Width, size.Height);
    }

    /// <summary>
    /// Closes the browser. The window calls it as it closes; it must come before the panel's own
    /// window goes, which the browser's is a child of.
    /// </summary>
    public void CloseBrowser() {
        if (_closed) {
            return;
        }

        _closed = true;

        if (_controller is { } controller) {
            var core = controller.CoreWebView2;
            core.WebMessageReceived -= OnWebMessageReceived;
            core.NavigationStarting -= OnNavigationStarting;
            core.FrameNavigationStarting -= OnFrameNavigationStarting;
            core.NewWindowRequested -= OnNewWindowRequested;
            controller.AcceleratorKeyPressed -= OnAcceleratorKeyPressed;
            controller.MoveFocusRequested -= OnMoveFocusRequested;

            // Let go first: closing the browser gives the focus back to the panel, which would pass
            // it on to a browser that is no longer there.
            _controller = null;
            controller.Close();
        }
    }

    private void EnsureInitialized() {
        if (!IsInitialized) {
            throw new InvalidOperationException("The document view has not been initialized.");
        }
    }

    private void OnAcceleratorKeyPressed(object? sender, CoreWebView2AcceleratorKeyPressedEventArgs e) {
        var key = new DocumentKeyEventArgs(KeyData.Combine(
            e.VirtualKey,
            control: IsKeyDown(Keys.ControlKey),
            alt: IsKeyDown(Keys.Menu),
            shift: IsKeyDown(Keys.ShiftKey)
        ));

        if (e.KeyEventKind is CoreWebView2KeyEventKind.KeyDown or CoreWebView2KeyEventKind.SystemKeyDown) {
            AcceleratorKeyDown?.Invoke(this, key);
        } else {
            AcceleratorKeyUp?.Invoke(this, key);
        }

        e.Handled = key.Handled;
    }

    /// <summary>
    /// The browser does not say which modifiers go with a key. The keyboard's state as of the last
    /// message this thread took does, since the browser reports the key in one.
    /// </summary>
    private static bool IsKeyDown(Keys key) => NativeMethods.GetKeyState((int)key) < 0;

    private void OnMoveFocusRequested(object? sender, CoreWebView2MoveFocusRequestedEventArgs e) {
        e.Handled = true;
        TabbedOut?.Invoke(this, e.Reason != CoreWebView2MoveFocusReason.Previous);
    }

    private void OnWebMessageReceived(object? sender, CoreWebView2WebMessageReceivedEventArgs e) {
        if (ParsePageMessage(e.Source, e.WebMessageAsJson) is not { } parsed) {
            return;
        }

        MessageReceived?.Invoke(this, new PageMessageEventArgs(parsed.Type, parsed.Message, FilesOf(e)));
    }

    /// <summary>
    /// True when a message from <paramref name="source"/> comes from the app's own pages, the only
    /// ones that may talk to the host.
    /// </summary>
    internal static bool IsTrustedSource(string? source) =>
        source is not null && source.StartsWith(BaseUri.AbsoluteUri, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// A page message as the host reads it: from the app's own pages
    /// (<see cref="IsTrustedSource"/>), a JSON object with a string <c>type</c>.
    /// </summary>
    /// <param name="source">The URI of the document that sent it.</param>
    /// <param name="json">The message, as JSON.</param>
    /// <returns>
    /// Its type and the whole message; <see langword="null"/> (and a warning in the log) for
    /// anything else.
    /// </returns>
    internal static (string Type, JsonElement Message)? ParsePageMessage(string? source, string? json) {
        if (!IsTrustedSource(source)) {
            Log.Warning("Page message from an unexpected source ignored: {Source}", source);
            return null;
        }

        JsonElement message;

        try {
            using var document = JsonDocument.Parse(json ?? String.Empty);
            message = document.RootElement.Clone();
        } catch (JsonException ex) {
            Log.Warning(ex, "Page message is not valid JSON");
            return null;
        }

        if (message.ValueKind != JsonValueKind.Object
            || !message.TryGetProperty("type", out var typeProperty)
            || typeProperty.ValueKind != JsonValueKind.String) {
            Log.Warning("Page message without a type ignored: {Json}", json);
            return null;
        }

        return (typeProperty.GetString()!, message);
    }

    private static List<string> FilesOf(CoreWebView2WebMessageReceivedEventArgs e) {
        var files = new List<string>();

        if (e.AdditionalObjects is { } objects) {
            foreach (var item in objects) {
                if (item is CoreWebView2File file && !String.IsNullOrEmpty(file.Path)) {
                    files.Add(file.Path);
                }
            }
        }

        return files;
    }

    // After the page itself has loaded, nothing may take the view anywhere: app.js hands links
    // to the host and scrolls to in-page anchors itself, so any navigation that still starts
    // comes from something the plan's raw HTML did.
    private void OnNavigationStarting(object? sender, CoreWebView2NavigationStartingEventArgs e) {
        if (_navigation.TryPass(e.Uri)) {
            return;
        }

        Log.Information("Navigation blocked: {Uri}", UrlHelper.ForLog(e.Uri));
        e.Cancel = true;
    }

    private void OnFrameNavigationStarting(object? sender, CoreWebView2NavigationStartingEventArgs e) {
        Log.Information("Frame navigation blocked: {Uri}", UrlHelper.ForLog(e.Uri));
        e.Cancel = true;
    }

    private void OnNewWindowRequested(object? sender, CoreWebView2NewWindowRequestedEventArgs e) {
        Log.Information("New window blocked: {Uri}", UrlHelper.ForLog(e.Uri));
        e.Handled = true;
    }

    private static class NativeMethods {
        [DllImport("user32.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        public static extern IntPtr GetFocus();

        [DllImport("user32.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool IsChild(IntPtr parent, IntPtr window);

        [DllImport("user32.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        public static extern short GetKeyState(int virtualKey);
    }
}
