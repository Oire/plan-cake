using Oire.PlanCake.Utils;
using Serilog;
using WxKit;
using static Oire.PlanCake.Utils.Localization;

namespace Oire.PlanCake.Ui;

/// <summary>
/// File → Open from link: asks for the link of a Markdown file to download and open. The link is
/// checked before the dialog closes, so a link that is not http(s) keeps the dialog open.
/// </summary>
internal sealed class OpenLinkDialog: Dialog {
    private readonly TextCtrl urlTextBox;

    /// <param name="parent">The window the dialog opens over.</param>
    /// <param name="initialUrl">The link the box starts with (one found on the clipboard), if any.</param>
    public OpenLinkDialog(Window? parent, string? initialUrl = null) : base(parent, _("Open from link")) {
        TextDirection.Apply(this);

        var urlLabel = new StaticText(this, _("&Link:")) { Name = "urlLabel" };
        urlTextBox = new TextCtrl(this, initialUrl ?? String.Empty) { Name = "urlTextBox" };
        TextDirection.KeepLeftToRight(urlTextBox);
        var okButton = new Button(this, _("&OK"), StandardId.Ok) { Name = "okButton" };
        var cancelButton = new Button(this, _("&Cancel"), StandardId.Cancel) { Name = "cancelButton" };
        okButton.SetDefault();

        var layout = new BoxSizer(Orientation.Horizontal);
        layout.Add(urlLabel, SizerFlags.Default.CenterVertical().Border(Direction.Right, FromDip(6)));
        layout.Add(urlTextBox, new SizerFlags(1).CenterVertical());
        DialogButtons.LayOut(this, layout, okButton, cancelButton);

        MinClientSize = new Size(FromDip(520), -1);
        Fit();
        CenterOnParent();

        okButton.Click += OnOkClick;
        urlTextBox.SelectAll();
        urlTextBox.SetFocus();
    }

    /// <summary>The link the user entered, trimmed.</summary>
    public string Url => urlTextBox.Value.Trim();

    /// <summary>Why <paramref name="text"/> cannot be opened, or <see langword="null"/> when it can.</summary>
    internal static string? Validate(string? text) {
        if (String.IsNullOrWhiteSpace(text)) {
            return _("Please enter a link.");
        }

        return UrlHelper.IsValidHttpUrl(text, out var _)
            ? null
            : _("Please enter a valid link starting with http:// or https://.");
    }

    private void OnOkClick(object? sender, CommandEventArgs e) {
        if (Validate(urlTextBox.Value) is { } error) {
            Log.Debug("Link rejected: {Url}", UrlHelper.ForLog(Url));
            DialogHelper.Show(error, _("Invalid link"), MessageIcon.Warning);
            urlTextBox.SetFocus();

            return;
        }

        EndModal(StandardId.Ok);
    }
}
