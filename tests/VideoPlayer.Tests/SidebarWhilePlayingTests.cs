namespace VideoPlayer.Tests;

// Answers: is there a menu row or key that does nothing while a video is open? The playlist panel is hidden then (#67), so the
// 사이드바 row said it toggled the panel and the P key did, and neither showed anything. (Found by a real-app evaluator.)
public class SidebarWhilePlayingTests
{
    [Fact]
    public void The_menu_row_is_greyed_out_with_its_reason_while_media_is_open()
    {
        var xaml = RepoSources.Read(Path.Combine("src", "VideoPlayer.App", "MainWindow.xaml"));
        Assert.Contains("<MenuItem Tag=\"sidebar\" Header=\"사이드바\"", xaml, StringComparison.Ordinal);

        var code = RepoSources.MainWindowCode();
        Assert.Contains("SetMenuEnabled(menu, \"sidebar\", !shell.IsImmersive);", code, StringComparison.Ordinal);

        // The reason takes the shortcut column, and the P comes back when the row is enabled again.
        var reasons = RepoSources.Read(Path.Combine("src", "VideoPlayer.App", "MenuReasons.cs"));
        Assert.Contains("(\"sidebar\", \"P\")", reasons, StringComparison.Ordinal);
        Assert.Contains("\"sidebar\" => \"영상 없을 때만\"", reasons, StringComparison.Ordinal);
    }

    [Fact]
    public void The_P_key_says_why_nothing_opened_instead_of_doing_nothing()
    {
        var code = RepoSources.MainWindowCode();
        var at = code.IndexOf("case Key.P when Keyboard.Modifiers == ModifierKeys.None:", StringComparison.Ordinal);
        Assert.True(at > 0);
        var branch = code[at..Math.Min(code.Length, at + 500)];
        Assert.Contains("_session.Shell.IsImmersive", branch, StringComparison.Ordinal);
        Assert.Contains("UiCopy.SidebarHiddenWhilePlaying", branch, StringComparison.Ordinal);
    }
}
