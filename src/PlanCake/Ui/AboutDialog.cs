using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using Microsoft.Win32;
using Oire.PlanCake.Utils;
using Serilog;
using WxKit;
using static Oire.PlanCake.Utils.Localization;
using App = Oire.PlanCake.Utils.Constants.App;

namespace Oire.PlanCake.Ui;

/// <summary>
/// Help → About PlanCake: the product, its version, the copyright, a link to the repository,
/// "Copy info", which puts what a bug report needs on the clipboard, and "Licenses", which opens
/// PlanCake's license and the third-party notices.
/// </summary>
internal sealed class AboutDialog: Dialog {
    /// <summary>How long "Copied" stays.</summary>
    private static readonly TimeSpan _statusTime = TimeSpan.FromSeconds(2);

    private readonly StaticText copyInfoStatusLabel;
    private readonly Timer _copyInfoStatusTimer = new();
    private readonly LiveRegion _liveRegion;

    /// <param name="parent">The window the dialog opens over.</param>
    public AboutDialog(Window? parent) : base(parent, _("About PlanCake")) {
        TextDirection.Apply(this);

        var appNameLabel = new StaticText(this, App.Name) { Name = "appNameLabel" };

        using (var font = new Font(14, FontFamily.Default, FontStyle.Normal, FontWeight.Bold)) {
            appNameLabel.Font = font;
        }

        var descriptionLabel = new StaticText(
            this, _("Read Markdown files comfortably and leave notes right where they belong")
        ) { Name = "descriptionLabel" };
        var versionLabel = new StaticText(this, _("Version {0}", ProductVersion)) { Name = "versionLabel" };
        var copyrightLabel = new StaticText(this, TextDirection.Embed(Copyright)) { Name = "copyrightLabel" };
        var repoLink = new HyperlinkCtrl(this, _("PlanCake on GitHub"), App.RepoUrl) { Name = "repoLink" };
        var copyInfoButton = new Button(this, _("&Copy info")) { Name = "copyInfoButton" };
        var licensesButton = new Button(this, _("&Licenses")) { Name = "licensesButton" };
        copyInfoStatusLabel = new StaticText(this, String.Empty) { Name = "copyInfoStatusLabel" };
        var okButton = new Button(this, _("&OK"), StandardId.Ok) { Name = "okButton" };
        okButton.SetDefault();
        EscapeId = StandardId.Ok;
        _liveRegion = new LiveRegion(this);

        var infoButtons = new BoxSizer(Orientation.Horizontal);
        infoButtons.Add(copyInfoButton, SizerFlags.Default.Border(Direction.Right, FromDip(6)));
        infoButtons.Add(licensesButton);

        var layout = new BoxSizer(Orientation.Vertical);
        layout.Add(appNameLabel, SizerFlags.Default.Border(Direction.Bottom, FromDip(8)));
        layout.Add(descriptionLabel, SizerFlags.Default.Border(Direction.Bottom, FromDip(8)));
        layout.Add(versionLabel, SizerFlags.Default.Border(Direction.Bottom, FromDip(4)));
        layout.Add(copyrightLabel, SizerFlags.Default.Border(Direction.Bottom, FromDip(8)));
        layout.Add(repoLink, SizerFlags.Default.Border(Direction.Bottom, FromDip(8)));
        layout.Add(infoButtons);
        layout.Add(copyInfoStatusLabel, SizerFlags.Default.Expand().Border(Direction.Top, FromDip(8)));
        DialogButtons.LayOut(this, layout, okButton);
        Fit();
        CenterOnParent();

        repoLink.Click += OnRepoLinkClick;
        copyInfoButton.Click += OnCopyInfoClick;
        licensesButton.Click += OnLicensesClick;
        _copyInfoStatusTimer.Tick += (_, _) => copyInfoStatusLabel.Label = String.Empty;
        Destroying += (_, _) => _copyInfoStatusTimer.Dispose();
        okButton.SetFocus();
    }

    /// <summary>The version GitVersion gives the build.</summary>
    internal static string ProductVersion =>
        typeof(AboutDialog).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
        ?? String.Empty;

    /// <summary>
    /// The copyright line of the executable (<c>Copyright</c> in the project file), the same one
    /// its file properties and the installer show. A legal notice, so it is not translated.
    /// </summary>
    internal static string Copyright =>
        typeof(AboutDialog).Assembly.GetCustomAttribute<AssemblyCopyrightAttribute>()?.Copyright ?? String.Empty;

    /// <summary>What "Copy info" puts on the clipboard. English on purpose: it goes into bug reports.</summary>
    internal static string Info(string version, string osVersion) => String.Join(
        Environment.NewLine,
        $"{App.Name} {version}",
        $"OS: {osVersion}",
        $".NET: {Environment.Version}",
        $"OS locale: {CultureInfo.InstalledUICulture.EnglishName}",
        $"App locale: {Utils.Localization.GetCurrentCulture().EnglishName}",
        $"Portable: {(App.IsPortable ? "yes" : "no")}"
    );

    private void OnRepoLinkClick(object? sender, HyperlinkEventArgs e) {
        try {
            Process.Start(new ProcessStartInfo(App.RepoUrl) { UseShellExecute = true })?.Dispose();
        } catch (Exception ex) when (ex is Win32Exception or InvalidOperationException) {
            Log.Error(ex, "Unable to open {Url}", App.RepoUrl);
            DialogHelper.Show(_("Unable to open {0}", App.RepoUrl), _("Error"), MessageIcon.Error);
        }
    }

    /// <summary>
    /// The files "Licenses" opens, next to the executable: PlanCake's own license, then the
    /// notices of the components it carries (which ends up in front). The installer and the
    /// portable zip ship both.
    /// </summary>
    internal static IReadOnlyList<string> LicenseFiles(string folder) => [
        Path.Combine(folder, "LICENSE.txt"),
        Path.Combine(folder, "THIRD-PARTY-NOTICES.txt"),
    ];

    /// <summary>
    /// Opens the license files in Notepad. They are the application's own plain-text files, so
    /// no file association is involved.
    /// </summary>
    private void OnLicensesClick(object? sender, CommandEventArgs e) {
        var notepad = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "notepad.exe");

        foreach (var path in LicenseFiles(AppContext.BaseDirectory)) {
            try {
                if (!File.Exists(path)) {
                    throw new FileNotFoundException("The license file is missing", path);
                }

                Process.Start(new ProcessStartInfo(notepad) { ArgumentList = { path }, UseShellExecute = false })?.Dispose();
            } catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or FileNotFoundException) {
                Log.Error(ex, "Unable to open {Path}", path);
                DialogHelper.Show(_("Unable to open {0}", path), _("Error"), MessageIcon.Error);
                return;
            }
        }
    }

    private void OnCopyInfoClick(object? sender, CommandEventArgs e) {
        if (Clipboard.SetText(Info(ProductVersion, FriendlyOsVersion()))) {
            copyInfoStatusLabel.Label = _("Copied");
        } else {
            Log.Error("Unable to copy the program information to the clipboard");
            copyInfoStatusLabel.Label = _("Unable to copy to the clipboard.");
        }

        // A label that changes is silent; the live region is what a screen reader speaks.
        _liveRegion.Announce(copyInfoStatusLabel.Label);
        _copyInfoStatusTimer.Start(_statusTime, oneShot: true);
    }

    /// <summary>
    /// The Windows edition and build as people know it: <c>Windows 11 Pro 24H2 (Build 26100)</c>.
    /// The registry's product name still says Windows 10 on many Windows 11 machines; Windows 11
    /// starts at build 22000.
    /// </summary>
    private static string FriendlyOsVersion() {
        try {
            using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion");

            if (key?.GetValue("ProductName") is string productName) {
                var build = key.GetValue("CurrentBuildNumber") as string;

                if (Int32.TryParse(build, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number) && number >= 22000) {
                    productName = productName.Replace("Windows 10", "Windows 11", StringComparison.Ordinal);
                }

                if (key.GetValue("DisplayVersion") is string displayVersion) {
                    productName += $" {displayVersion}";
                }

                return build is null ? productName : $"{productName} (Build {build})";
            }
        } catch (Exception ex) when (ex is System.Security.SecurityException or IOException or UnauthorizedAccessException) {
            Log.Warning(ex, "Unable to read the Windows version from the registry");
        }

        return Environment.OSVersion.ToString();
    }
}
