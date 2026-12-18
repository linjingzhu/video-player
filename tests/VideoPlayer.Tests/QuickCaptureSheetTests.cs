namespace VideoPlayer.Tests;

// Answers: does the quick menu's 화면캡처 tile open the same capture sheet as View > Capture? (P4, e4 D-1: it opened a separate
// light window with a red close button while the menu opened a dark sheet at the top right.) How it looks is checked on the
// running app; this pins that the tile no longer builds its own window.
public class QuickCaptureSheetTests
{
    [Fact]
    public void Quick_menu_capture_tile_opens_the_shared_capture_sheet()
    {
        var code = RepoSources.MainWindowCode();
        Assert.Contains("ShowQuickCaptureSheet();", code, StringComparison.Ordinal);
        var at = code.IndexOf("private void ShowQuickCaptureSheet()", StringComparison.Ordinal);
        Assert.True(at > 0);
        var body = code[at..Math.Min(code.Length, at + 400)];
        Assert.Contains("OpenCaptureSheet();", body, StringComparison.Ordinal);
        Assert.DoesNotContain("new Window", body, StringComparison.Ordinal);
    }

    [Fact]
    public void The_old_capture_window_is_gone()
    {
        var code = RepoSources.MainWindowCode();
        Assert.DoesNotContain("_quickCaptureWindow", code, StringComparison.Ordinal);
        Assert.DoesNotContain("ShowQuickCaptureWindow", code, StringComparison.Ordinal);
    }
}
