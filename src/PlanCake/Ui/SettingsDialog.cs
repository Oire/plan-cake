using System.ComponentModel;
using System.Diagnostics;
using Oire.PlanCake.Notes;
using Oire.PlanCake.Utils;
using Oire.PlanCake.Utils.Enums;
using Serilog;
using WxKit;
using static Oire.PlanCake.Utils.Localization;
using App = Oire.PlanCake.Utils.Constants.App;

namespace Oire.PlanCake.Ui;

/// <summary>
/// File → Settings: every setting of Technical details → "Settings" in the plan, on three tabs
/// (General, Notes, Advanced). OK writes them to <see cref="Config"/> and saves the file; the
/// window then applies them without a restart. Cancel and Escape leave <see cref="Config"/> as it was.
/// </summary>
internal sealed class SettingsDialog: Dialog {
    /// <summary>The index of the Notes tab, which holds the markers.</summary>
    private const int NotesPage = 1;

    /// <summary>The width a label wraps at, in logical pixels.</summary>
    private const int LabelWidth = 230;

    /// <summary>How long the typing in a marker's box must pause before its error is said.</summary>
    private static readonly TimeSpan _typingPause = TimeSpan.FromMilliseconds(700);

    private readonly Notebook tabControl;
    private readonly ChoiceBox<string> languageComboBox;
    private readonly ChoiceBox<string> documentLanguageComboBox;
    private readonly ChoiceBox<ExternalChangeAction> externalChangeComboBox;
    private readonly CheckBox confirmNoteDeleteCheckBox;
    private readonly CheckBox confirmTaskToggleCheckBox;
    private readonly CheckBox showNotesListCheckBox;
    private readonly CheckBox checkUpdatesOnStartupCheckBox;
    private readonly ChoiceBox<UpdateCheckInterval> updateIntervalComboBox;
    private readonly TextCtrl openingMarkerTextBox;
    private readonly TextCtrl closingMarkerTextBox;
    private readonly StaticText markersErrorLabel;
    private readonly ChoiceBox<BlockEnterAction> blockEnterComboBox;
    private readonly ChoiceBox<NoteEnterAction> noteEnterComboBox;
    private readonly CheckBox convertToUtf8CheckBox;
    private readonly LiveRegion _liveRegion;

    /// <summary>The first field of each tab, which Ctrl+Tab lands on.</summary>
    private readonly Window[] _firstFields;

    /// <summary>
    /// The red of the markers error: 4.5:1 or more against the dialog and its tabs. Not used in
    /// high contrast.
    /// </summary>
    internal static readonly Color ErrorColor = new(0xC4, 0x2B, 0x1C);

    /// <summary>Says a new reason the markers cannot be used once the typing pauses.</summary>
    private readonly Timer _markersErrorTimer = new();

    /// <summary>The reason last spoken, so the same one is not said again on every key press.</summary>
    private string? _spokenMarkersError;

    /// <param name="parent">The window the dialog opens over.</param>
    public SettingsDialog(Window? parent) : base(parent, _("Settings")) {
        TextDirection.Apply(this);
        tabControl = new Notebook(this) { Name = "tabControl" };

        // A label right before each field, so a screen reader names the field after it.
        var general = AddPage("generalTab", _("General"));
        languageComboBox = AddChoice(
            general, 0, "languageComboBox", _("&Interface language:"),
            LanguageList.InterfaceLanguages(_("System default")).Select(option => (option.Code, option.Name))
        );
        documentLanguageComboBox = AddChoice(
            general, 1, "documentLanguageComboBox", _("&Document language:"),
            LanguageList.DocumentLanguages().Select(option => (option.Code, option.Name))
        );
        externalChangeComboBox = AddChoice(general, 2, "externalChangeComboBox", _("&When the file changes on disk:"), [
            (ExternalChangeAction.AutoReload, _("Reload it")),
            (ExternalChangeAction.Ask, _("Ask before reloading it")),
        ]);
        confirmNoteDeleteCheckBox = AddCheckBox(general, 3, "confirmNoteDeleteCheckBox", _("Ask before deleting a &note"));
        confirmTaskToggleCheckBox = AddCheckBox(
            general, 4, "confirmTaskToggleCheckBox", _("Ask before checking or unchecking a &task")
        );
        showNotesListCheckBox = AddCheckBox(general, 5, "showNotesListCheckBox", _("Show the notes &list"));
        checkUpdatesOnStartupCheckBox = AddCheckBox(
            general, 6, "checkUpdatesOnStartupCheckBox", _("Check for &updates on startup")
        );
        updateIntervalComboBox = AddChoice(
            general, 7, "updateIntervalComboBox", _("Check for updates in the &background:"), UpdateIntervalOptions()
        );

        var notes = AddPage("notesTab", _("Notes"));
        openingMarkerTextBox = AddTextBox(notes, 0, "openingMarkerTextBox", _("O&pening marker:"));
        closingMarkerTextBox = AddTextBox(
            notes, 1, "closingMarkerTextBox",
            _("Clo&sing marker (leave empty for a single marker that runs to the end of the line):")
        );
        TextDirection.KeepLeftToRight(openingMarkerTextBox, closingMarkerTextBox);
        markersErrorLabel = new StaticText(notes.Page, String.Empty) { Name = "markersErrorLabel" };
        notes.Grid.Add(markersErrorLabel, new GridPosition(2, 0), new GridSpan(1, 2), SizerFlags.Default.Expand());
        blockEnterComboBox = AddChoice(notes, 3, "blockEnterComboBox", _("&Enter or a click on a block:"), [
            (BlockEnterAction.AddNote, _("Adds a note")),
            (BlockEnterAction.ContextMenu, _("Opens the context menu")),
        ]);

        // The items stay short enough to show whole in the closed box; the label says Ctrl+Enter.
        var ctrlEnter = HostCommands.KeyText(Keys.Control | Keys.Enter);
        noteEnterComboBox = AddChoice(
            notes, 4, "noteEnterComboBox", _("Enter in the note dialo&g ({0} does the other):", ctrlEnter), [
                (NoteEnterAction.Save, _("Saves the note")),
                (NoteEnterAction.NewLine, _("Starts a new line")),
            ]
        );

        var advanced = AddPage("advancedTab", _("Advanced"));
        convertToUtf8CheckBox = AddCheckBox(advanced, 0, "convertToUtf8CheckBox", _("Con&vert to UTF-8 on opening"));

        // The portable version registers nothing, so Windows has no PlanCake page to open.
        AddDefaultAppButton(advanced, DefaultApps.ShowsSettingsButton(App.IsPortable, DefaultApps.IsRegistered()));

        var okButton = new Button(this, _("&OK"), StandardId.Ok) { Name = "okButton" };
        var cancelButton = new Button(this, _("&Cancel"), StandardId.Cancel) { Name = "cancelButton" };
        okButton.SetDefault();
        _liveRegion = new LiveRegion(this);
        _firstFields = [languageComboBox, openingMarkerTextBox, convertToUtf8CheckBox];

        // An error stands out by its "Error:" prefix first; the red is extra, and high contrast
        // keeps the theme's own text color.
        if (!HighContrast.IsOn) {
            markersErrorLabel.ForegroundColor = ErrorColor;
        }

        LoadSettings();

        var layout = new BoxSizer(Orientation.Vertical);
        layout.Add(tabControl, new SizerFlags(1).Expand());
        DialogButtons.LayOut(this, layout, okButton, cancelButton);
        MinClientSize = FromDip(new Size(520, 390));
        Fit();
        CenterOnParent();
        ShowMarkersError();

        openingMarkerTextBox.TextChanged += OnMarkerTextChanged;
        closingMarkerTextBox.TextChanged += OnMarkerTextChanged;
        _markersErrorTimer.Tick += OnMarkersErrorTimerTick;
        tabControl.PageChanged += OnTabChanged;
        okButton.Click += OnOkClick;
        Destroying += (_, _) => _markersErrorTimer.Dispose();

        // The first field of the first tab, not the tab strip.
        languageComboBox.SetFocus();
    }

    /// <summary>A tab of the dialog: its panel, and the grid its labels and fields go into.</summary>
    private readonly record struct SettingsPage(Panel Page, GridBagSizer Grid);

    private SettingsPage AddPage(string name, string title) {
        var page = new Panel(tabControl) { Name = name };
        var grid = new GridBagSizer(new Size(FromDip(8), FromDip(8)));
        var border = new BoxSizer(Orientation.Vertical);
        border.Add(grid, new SizerFlags(1).Expand().Border(Direction.All, FromDip(10)));
        page.Sizer = border;
        tabControl.AddPage(page, title);

        return new SettingsPage(page, grid);
    }

    private void AddLabel(SettingsPage page, int row, string fieldName, string text) {
        var label = new StaticText(page.Page, text) {
            Name = fieldName.Replace("ComboBox", "Label", StringComparison.Ordinal)
                .Replace("TextBox", "Label", StringComparison.Ordinal),
        };
        label.Wrap(FromDip(LabelWidth));
        page.Grid.Add(label, new GridPosition(row, 0), flags: SizerFlags.Default.CenterVertical());
    }

    private ChoiceBox<T> AddChoice<T>(
        SettingsPage page, int row, string name, string label, IEnumerable<(T Value, string Text)> choices
    ) {
        AddLabel(page, row, name, label);
        var box = new ChoiceBox<T>(page.Page, choices) { Name = name };
        AddField(page, row, box);

        return box;
    }

    private TextCtrl AddTextBox(SettingsPage page, int row, string name, string label) {
        AddLabel(page, row, name, label);
        var box = new TextCtrl(page.Page) { Name = name };
        AddField(page, row, box);

        return box;
    }

    private static void AddField(SettingsPage page, int row, Window field) {
        page.Grid.Add(field, new GridPosition(row, 1), flags: SizerFlags.Default.Expand().CenterVertical());

        if (row == 0) {
            page.Grid.AddGrowableColumn(1);
        }
    }

    private static CheckBox AddCheckBox(SettingsPage page, int row, string name, string text) {
        var box = new CheckBox(page.Page, text) { Name = name };
        page.Grid.Add(box, new GridPosition(row, 0), new GridSpan(1, 2));

        return box;
    }

    private void AddDefaultAppButton(SettingsPage page, bool show) {
        var label = new StaticText(page.Page, _("Windows lets only you choose which program opens Markdown files. This button opens PlanCake's page in Windows Settings, where you can choose PlanCake for .md and .markdown files.")) {
            Name = "defaultAppLabel",
        };
        label.Wrap(FromDip(2 * LabelWidth));
        var button = new Button(page.Page, _("Choose PlanCake for &Markdown files in Windows Settings...")) {
            Name = "defaultAppButton",
        };
        button.Click += OnDefaultAppClick;
        label.Show(show);
        button.Show(show);
        page.Grid.Add(label, new GridPosition(1, 0), new GridSpan(1, 2));
        page.Grid.Add(button, new GridPosition(2, 0), new GridSpan(1, 2));
    }

    /// <summary>True when OK was pressed but the settings file could not be written.</summary>
    public bool SaveFailed { get; private set; }

    /// <summary>
    /// Why the markers cannot delimit a note (or be stored in the settings file), in the
    /// interface language; <see langword="null"/> when they can.
    /// </summary>
    internal static string? DescribeMarkersError(string opening, string closing) {
        ArgumentNullException.ThrowIfNull(opening);
        ArgumentNullException.ThrowIfNull(closing);

        var error = new NoteMarkers(opening, closing).Validate();

        if (error == NoteMarkersError.None && !(Config.CanStore(opening) && Config.CanStore(closing))) {
            return _("A marker cannot start or end with a double quote.");
        }

        return LocalizedText.MarkersError(error);
    }

    /// <summary>
    /// The background update check intervals the dialog offers, in the order of
    /// <see cref="UpdateCheckInterval"/> (most frequent first, never last), in the interface language.
    /// </summary>
    internal static IReadOnlyList<(UpdateCheckInterval Interval, string Text)> UpdateIntervalOptions() => [
        (UpdateCheckInterval.Daily, _("Once a day")),
        (UpdateCheckInterval.EveryThreeDays, _("Every 3 days")),
        (UpdateCheckInterval.Weekly, _("Once a week")),
        (UpdateCheckInterval.Monthly, _("Once a month")),
        (UpdateCheckInterval.Never, _("Never")),
    ];

    private void LoadSettings() {
        var general = Config.General;
        var notes = Config.Notes;

        languageComboBox.Value = LanguageList.Find(LanguageList.InterfaceLanguages(String.Empty), general.Language).Code;
        documentLanguageComboBox.Value = general.DefaultDocumentLanguage;
        externalChangeComboBox.Value = general.ExternalChangeAction;
        confirmNoteDeleteCheckBox.IsChecked = general.ConfirmNoteDelete;
        confirmTaskToggleCheckBox.IsChecked = general.ConfirmTaskToggle;
        showNotesListCheckBox.IsChecked = general.ShowNotesList;
        checkUpdatesOnStartupCheckBox.IsChecked = general.CheckForUpdatesOnStartup;
        updateIntervalComboBox.Value = general.UpdateCheckInterval;

        openingMarkerTextBox.ChangeValue(notes.OpeningMarker);
        closingMarkerTextBox.ChangeValue(notes.ClosingMarker);
        blockEnterComboBox.Value = notes.BlockEnterAction;
        noteEnterComboBox.Value = notes.NoteEnterAction;

        convertToUtf8CheckBox.IsChecked = Config.Advanced.ConvertToUtf8;
    }

    /// <summary>What the label under the markers says for <paramref name="error"/>: empty when there is none.</summary>
    internal static string MarkersErrorText(string? error) => error is null ? String.Empty : _("Error: {0}", error);

    private void OnMarkerTextChanged(object? sender, CommandEventArgs e) {
        ShowMarkersError();
        _markersErrorTimer.Start(_typingPause, oneShot: true);
    }

    /// <summary>
    /// Says the reason the markers cannot be used when it is new, once the typing pauses: the label
    /// is silent, and JAWS reads a box's description in neither of its modes (docs/jaws-spike.md).
    /// </summary>
    private void OnMarkersErrorTimerTick(object? sender, TimerEventArgs e) {
        var error = DescribeMarkersError(openingMarkerTextBox.Value, closingMarkerTextBox.Value);

        if (error is not null && error != _spokenMarkersError) {
            _liveRegion.Announce(MarkersErrorText(error));
        }

        _spokenMarkersError = error;
    }

    /// <summary>Shows why the markers cannot be used in the label under them, and returns it.</summary>
    private string? ShowMarkersError() {
        var error = DescribeMarkersError(openingMarkerTextBox.Value, closingMarkerTextBox.Value);
        markersErrorLabel.LabelText = MarkersErrorText(error);
        markersErrorLabel.Wrap(FromDip(2 * LabelWidth));
        markersErrorLabel.Parent?.Layout();

        return error;
    }

    /// <summary>
    /// Ctrl+Tab and Ctrl+Shift+Tab land on the first field of the tab they switch to, not on the
    /// tab strip (as in SIC), and never leave the focus on a field that is hidden now. The arrow
    /// keys on the strip, which has the focus then, keep moving between tabs. Deferred: the tab
    /// control still switches its pages after this event. The page comes from the control: the
    /// event's own <c>Selection</c> is always 0 in WxKit 0.2.0-preview.6.
    /// </summary>
    private void OnTabChanged(object? sender, BookCtrlEventArgs e) {
        e.Skip();

        if (tabControl.HasFocus) {
            return;
        }

        Application.Post(() => {
            if (!IsDisposed && tabControl.Selection is >= 0 and var page) {
                _firstFields[page].SetFocus();
            }
        });
    }

    /// <summary>
    /// Opens PlanCake's page in Windows Settings → Default apps. A launcher, not a setting: it
    /// saves nothing, and the dialog stays open.
    /// </summary>
    private void OnDefaultAppClick(object? sender, CommandEventArgs e) {
        try {
            Process.Start(new ProcessStartInfo(DefaultApps.SettingsUri) { UseShellExecute = true })?.Dispose();
        } catch (Exception ex) when (ex is Win32Exception or InvalidOperationException) {
            Log.Error(ex, "Unable to open {Uri}", DefaultApps.SettingsUri);
            DialogHelper.Show(_("Unable to open Windows Settings."), _("Error"), MessageIcon.Error);
        }
    }

    private void OnOkClick(object? sender, CommandEventArgs e) {
        if (ShowMarkersError() is { } error) {
            Log.Debug("Settings: markers rejected: {Error}", error);
            DialogHelper.Show(error, _("The markers cannot be used"), MessageIcon.Warning);
            tabControl.Selection = NotesPage;
            openingMarkerTextBox.SetFocus();

            return;
        }

        SaveSettings();
        EndModal(StandardId.Ok);
    }

    private void SaveSettings() {
        var general = Config.General;
        var notes = Config.Notes;

        general.Language = languageComboBox.Value;
        general.DefaultDocumentLanguage = documentLanguageComboBox.Value;
        general.ExternalChangeAction = externalChangeComboBox.Value;
        general.ConfirmNoteDelete = confirmNoteDeleteCheckBox.IsChecked;
        general.ConfirmTaskToggle = confirmTaskToggleCheckBox.IsChecked;
        general.ShowNotesList = showNotesListCheckBox.IsChecked;
        general.CheckForUpdatesOnStartup = checkUpdatesOnStartupCheckBox.IsChecked;
        general.UpdateCheckInterval = updateIntervalComboBox.Value;

        notes.OpeningMarker = openingMarkerTextBox.Value;
        notes.ClosingMarker = closingMarkerTextBox.Value;
        notes.BlockEnterAction = blockEnterComboBox.Value;
        notes.NoteEnterAction = noteEnterComboBox.Value;

        Config.Advanced.ConvertToUtf8 = convertToUtf8CheckBox.IsChecked;

        SaveFailed = !Config.Save();
        Log.Information("Settings saved: failed={Failed}", SaveFailed);
    }

    /// <summary>A drop-down list of a setting's values, each with the text shown for it.</summary>
    private sealed class ChoiceBox<T>: Choice {
        private readonly List<T> _values;

        public ChoiceBox(Window parent, IEnumerable<(T Value, string Text)> choices) : this(parent, choices.ToList()) { }

        private ChoiceBox(Window parent, List<(T Value, string Text)> choices)
            : base(parent, choices.Select(choice => choice.Text)) =>
            _values = [.. choices.Select(choice => choice.Value)];

        /// <summary>The value selected; one that is not in the list selects the first.</summary>
        public T Value {
            get => _values[Math.Max(Selection, 0)];
            set => Selection = Math.Max(_values.IndexOf(value), 0);
        }
    }
}
