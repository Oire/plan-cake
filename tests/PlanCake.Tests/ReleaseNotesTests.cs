using AwesomeAssertions;
using NetSparkleUpdater;
using Oire.PlanCake.Ui;
using Oire.PlanCake.Utils;
using Xunit;

namespace Oire.PlanCake.Tests;

/// <summary>The release notes of an update as the update window shows them, in plain text.</summary>
[Collection(LocalizationCollection.Name)]
public class ReleaseNotesTests {
    public ReleaseNotesTests() => Localization.SetLanguage("en-US");

    [Theory]
    [InlineData("- **Fit to file size**: pick a size ([#24](https://github.com/Oire/plan-cake/issues/24))", "• Fit to file size: pick a size (#24)")]
    [InlineData("Available via **Convert &gt; Fit to File Size**", "Available via Convert > Fit to File Size")]
    [InlineData("## What's new\r\n\r\n\r\n\r\n* Use `--input` now", "What's new\n\n• Use --input now")]
    [InlineData("<h2>Fixes</h2><ul><li>One</li><li>Two &amp; three</li></ul>", "Fixes\n\n• One\n\n• Two & three")]
    [InlineData("1.5 < 2 and 3 > 2", "1.5 < 2 and 3 > 2")]
    [InlineData("   ", "")]
    public void ToPlainText_ReadsAsPlainLines(string notes, string text) =>
        ReleaseNotes.ToPlainText(notes).Should().Be(text);

    [Fact]
    public void Describe_PutsTheNewestFirstUnderItsTitle() {
        var updates = new List<AppCastItem> {
            new() { Version = "1.9.0", Description = "- Older" },
            new() { Version = "1.10.0", Description = "- Newer" },
            new() { Version = "1.8.0", Description = "" },
        };

        ReleaseNotes.Describe(updates).Should().Be("PlanCake 1.10.0\n• Newer\n\nPlanCake 1.9.0\n• Older");
        ReleaseNotes.Newest(updates)!.Version.Should().Be("1.10.0");
    }

    [Fact]
    public void Describe_SaysSoWhenThereAreNone() =>
        ReleaseNotes.Describe([new AppCastItem { Version = "2.0" }]).Should()
            .Be("No release notes were published with this update.");

    [Theory]
    [InlineData(512, "1 KB")]
    [InlineData(1536, "2 KB")]
    [InlineData(5 * 1024 * 1024 + 300 * 1024, "5.3 MB")]
    public void FormatSize_RoundsToKilobytesOrMegabytes(long bytes, string text) =>
        DownloadProgressDialog.FormatSize(bytes).Should().Be(text);
}
