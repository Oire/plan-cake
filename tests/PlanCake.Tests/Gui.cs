using System.Collections.Concurrent;
using System.Runtime.ExceptionServices;
using Oire.PlanCake.Utils;
using WxKit;

namespace Oire.PlanCake.Tests;

/// <summary>
/// Runs test code that makes windows on a GUI thread with a wxWidgets application, which ends with
/// the test code. The windows are made and destroyed, never shown. One thread serves every test:
/// a process has one application at a time.
/// </summary>
/// <remarks>
/// While the application runs, only its thread may switch the interface language, and the end of
/// the application forgets the catalogs. So a test switches the language before or inside
/// <see cref="Run(Action)"/>, and the language is set again afterwards.
/// </remarks>
internal static class Gui {
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(60);
    private static readonly ConcurrentQueue<Exception> _unhandled = new();
    private static readonly BlockingCollection<Action> _work = StartThread();
    private static readonly Lock _gate = new();

    public static void Run(Action action) => Run(() => {
        action();
        return Task.CompletedTask;
    });

    /// <summary>Runs asynchronous test code, whose continuations stay on the GUI thread.</summary>
    public static void Run(Func<Task> action) {
        ArgumentNullException.ThrowIfNull(action);

        lock (_gate) {
            Exception? failure = null;
            _unhandled.Clear();
            var language = Localization.GetCurrentCulture().Name;
            using var done = new ManualResetEventSlim();

            _work.Add(() => {
                try {
                    Application.Run(() => {
                        // The application goes on while there is a window.
                        var keeper = new Frame(null, "PlanCake tests");
                        Localization.SetLanguage(language);
                        Application.Post(async () => {
                            try {
                                await action();
                            } catch (Exception ex) {
                                failure = ex;
                            } finally {
                                keeper.Destroy();
                                Application.Exit();
                            }
                        });
                    });
                } catch (Exception ex) {
                    failure ??= ex;
                } finally {
                    done.Set();
                }
            });

            if (!done.Wait(_timeout)) {
                throw new TimeoutException("The GUI test did not finish in time.");
            }

            Localization.SetLanguage(language);

            // Rethrown on the test's own thread, where the runner reports it.
            if (failure is not null) {
                ExceptionDispatchInfo.Throw(failure);
            }

            if (_unhandled.TryDequeue(out var unhandled)) {
                throw new InvalidOperationException("An event handler threw, or wxWidgets found a mistake.", unhandled);
            }
        }
    }

    /// <summary>
    /// Runs <paramref name="check"/> on each of the windows, and destroys them all whatever it finds.
    /// </summary>
    public static void ForEach(IReadOnlyList<TopLevelWindow> windows, Action<TopLevelWindow> check) {
        try {
            foreach (var window in windows) {
                check(window);
            }
        } finally {
            foreach (var window in windows) {
                window.Destroy();
            }
        }
    }

    /// <summary>The window with this name anywhere inside <paramref name="parent"/>.</summary>
    public static Window Find(Window parent, string name) => Descendants(parent).Single(window => window.Name == name);

    /// <summary>Every window inside <paramref name="parent"/>, in tab order.</summary>
    public static IEnumerable<Window> Descendants(Window parent) =>
        parent.Children.SelectMany(child => Descendants(child).Prepend(child));

    /// <summary>Waits, with the event loop running, until <paramref name="condition"/> holds.</summary>
    public static async Task WaitFor(Func<bool> condition, TimeSpan timeout) {
        var deadline = DateTime.UtcNow + timeout;

        while (!condition()) {
            if (DateTime.UtcNow > deadline) {
                throw new TimeoutException("What the test waits for did not happen in time.");
            }

            await Task.Delay(50);
        }
    }

    private static BlockingCollection<Action> StartThread() {
        var work = new BlockingCollection<Action>();

        // The test host has no manifest of its own, which wxWidgets warns about in a message box at
        // every start. VisualStyles gives the GUI thread PlanCake's; should that fail, no message
        // box may hold up the tests (this is wxWidgets' msw.no-manifest-check option).
        Environment.SetEnvironmentVariable("wx_msw_no_manifest_check", "1");

        // Unhandled, either would show a dialog nobody closes.
        Application.UnhandledException += (_, e) => {
            e.Handled = true;
            _unhandled.Enqueue(e.Exception);
        };
        Application.AssertFailed += (_, e) => {
            e.Handled = true;
            _unhandled.Enqueue(new InvalidOperationException($"wxWidgets assertion failed: {e}"));
        };

        var thread = new Thread(() => {
            VisualStyles.Enable();

            foreach (var action in work.GetConsumingEnumerable()) {
                action();
            }
        }) { IsBackground = true, Name = "GUI tests" };

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();

        return work;
    }
}
