using VideoPlayer.Core.Shell;

namespace VideoPlayer.Tests;

// Answers: can the person open the playlist while a video plays in a window? (Three evaluators, e2, e3 and e1, asked for a way to
// the playlist during playback; the user decided it opens beside the picture and stays unavailable only in fullscreen.)
// Where it lands and how it looks is checked on the running app; this pins the rule and that no row or key does nothing.
public class SidebarAvailabilityTests
{
    [Fact]
    public void The_playlist_is_available_everywhere_except_fullscreen()
    {
        var shell = PlayerShell.Boot();
        Assert.True(shell.SidebarAvailable);

        shell.StageEmpty = false; // media open, windowed
        Assert.True(shell.IsImmersive);
        Assert.True(shell.SidebarAvailable);

        shell.EnterFullscreen();
        Assert.False(shell.SidebarAvailable);

        shell.ExitFullscreen();
        Assert.True(shell.SidebarAvailable);
    }

    [Fact]
    public void The_controller_floats_only_in_a_window_with_media_and_is_docked_in_fullscreen()
    {
        var shell = PlayerShell.Boot();
        Assert.False(shell.IsImmersive); // empty stage: docked

        shell.StageEmpty = false;
        Assert.True(shell.IsImmersive); // windowed with media: floating

        shell.EnterFullscreen();
        Assert.False(shell.IsImmersive); // fullscreen: docked

        shell.ExitFullscreen();
        Assert.True(shell.IsImmersive);
    }

    [Fact]
    public void The_menu_row_follows_the_rule_and_keeps_its_reason_for_fullscreen()
    {
        var xaml = RepoSources.Read(Path.Combine("src", "VideoPlayer.App", "MainWindow.xaml"));
        Assert.Contains("<MenuItem Tag=\"sidebar\" Header=\"재생목록\"", xaml, StringComparison.Ordinal);

        var code = RepoSources.MainWindowCode();
        Assert.Contains("SetMenuEnabled(menu, \"sidebar\", shell.SidebarAvailable);", code, StringComparison.Ordinal);
        Assert.Contains("if (!_session.Shell.SidebarAvailable)", code, StringComparison.Ordinal);

        // The reason takes the shortcut column, and the P comes back when the row is enabled again.
        var reasons = RepoSources.Read(Path.Combine("src", "VideoPlayer.App", "MenuReasons.cs"));
        Assert.Contains("(\"sidebar\", \"P\")", reasons, StringComparison.Ordinal);
        Assert.Contains("\"sidebar\" => \"전체화면에서는 불가\"", reasons, StringComparison.Ordinal);
    }

    [Fact]
    public void The_button_on_the_bar_is_grey_in_fullscreen_and_its_tooltip_says_why()
    {
        var code = RepoSources.MainWindowCode();
        var at = code.IndexOf("private void ApplySidebar()", StringComparison.Ordinal);
        Assert.True(at > 0);
        var body = code[at..Math.Min(code.Length, at + 700)];
        Assert.Contains("SidebarToggle.IsEnabled = _session.Shell.SidebarAvailable;", body, StringComparison.Ordinal);
        Assert.Contains("SidebarToggle.ToolTip = UiCopy.SidebarHiddenInFullscreen;", body, StringComparison.Ordinal);

        // A disabled button shows no tooltip unless it is told to.
        var xaml = RepoSources.Read(Path.Combine("src", "VideoPlayer.App", "MainWindow.xaml"));
        var button = xaml[xaml.IndexOf("<Button x:Name=\"SidebarToggle\"", StringComparison.Ordinal)..];
        Assert.Contains("ToolTipService.ShowOnDisabled=\"True\"", button[..button.IndexOf('>')], StringComparison.Ordinal);
    }

    [Fact]
    public void The_P_key_says_why_nothing_opened_in_fullscreen_instead_of_doing_nothing()
    {
        var code = RepoSources.MainWindowCode();
        var at = code.IndexOf("case Key.P when Keyboard.Modifiers == ModifierKeys.None:", StringComparison.Ordinal);
        Assert.True(at > 0);
        var branch = code[at..Math.Min(code.Length, at + 500)];
        Assert.Contains("!_session.Shell.SidebarAvailable", branch, StringComparison.Ordinal);
        Assert.Contains("UiCopy.SidebarHiddenInFullscreen", branch, StringComparison.Ordinal);
    }
}
