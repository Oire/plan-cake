using NetSparkleUpdater;
using Oire.PlanCake.Ui;
using Oire.PlanCake.Utils.Enums;
using WxKit;

namespace Oire.PlanCake.Tests;

/// <summary>
/// Every window PlanCake shows, for the tests that check something in all of them.
/// <c>MnemonicTests</c> and <c>TextDirectionTests</c> check that none is missing.
/// </summary>
internal static class AllWindows {
    /// <summary>The types of window the application has.</summary>
    public static IEnumerable<Type> Types => typeof(MainWindow).Assembly.GetTypes()
        .Where(type => type.IsSubclassOf(typeof(TopLevelWindow)) && !type.IsAbstract);

    /// <summary>Makes one of each, on the GUI thread; the caller destroys them (<see cref="Gui.ForEach"/>).</summary>
    public static IReadOnlyList<TopLevelWindow> Create() => [
        new MainWindow(),
        new NoteDialog(null, NoteDialogMode.Edit, "Excerpt", "Text", _ => null, NoteEnterAction.Save),
        new OpenLinkDialog(null),
        new OpeningDialog(null, "plan.md", Task.CompletedTask),
        new SettingsDialog(null),
        new AboutDialog(null),
        new ShortcutsDialog(null, ShortcutsDialog.BuildRows()),
        new UpdateAvailableDialog(
            null, [new AppCastItem { Version = "9.9.9.9", Description = "- Something new" }], "1.0.0.1",
            showSkip: true, showRemind: true, showReleaseNotes: true
        ),
        new DownloadProgressDialog(null, "9.9.9.9"),
    ];
}
