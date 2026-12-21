using WxKit;

namespace Oire.PlanCake.Utils;

/// <summary>
/// Shows a status message in the status bar and has the screen reader speak it. A status bar
/// alone is silent: JAWS reads it only when asked. The UI Automation notification the live region
/// raises is what makes the message heard wherever focus is, the WebView2 document included.
/// </summary>
/// <param name="window">The window whose status bar keeps the last message on screen.</param>
/// <param name="region">The live region of that window, which the screen reader speaks through.</param>
internal sealed class StatusAnnouncer(Frame window, LiveRegion region) {
    /// <summary>Sets the status text and speaks it. Safe to call from any thread.</summary>
    public void Announce(string message) {
        if (!Application.IsGuiThread) {
            Application.TryPost(() => Announce(message));
            return;
        }

        if (window.IsDisposed) {
            return;
        }

        window.SetStatusText(message);
        region.Announce(message);
    }
}
