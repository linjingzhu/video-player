using System.Text.RegularExpressions;

namespace VideoPlayer.Tests;

// Answers: after an episode is chosen from the sidebar, do Space and the arrow keys act on playback again?
// Source-text checks only; a person still has to click an episode and press Space to see it.
public class SidebarFocusTests
{
    private static string Code()
        => RepoSources.Read(Path.Combine("src", "VideoPlayer.App", "MainWindow.xaml.cs"));

    [Fact]
    public void A_double_click_on_an_episode_gives_focus_back_to_the_player()
    {
        var code = Code();
        var start = code.IndexOf("private void Sidebar_Activate(", StringComparison.Ordinal);
        var end = code.IndexOf("private void Sidebar_KeyDown(", start, StringComparison.Ordinal);
        Assert.True(start > 0 && end > start);
        var body = code[start..end];

        Assert.Contains("ActivateSidebarItem();", body, StringComparison.Ordinal);
        Assert.Contains("new Action(FocusStage)", body, StringComparison.Ordinal);
    }

    [Fact]
    public void Enter_in_the_list_keeps_focus_there_and_Space_is_left_to_play_and_pause()
    {
        var code = Code();
        var key = code.IndexOf("private void Sidebar_KeyDown(", StringComparison.Ordinal);
        var keyEnd = code.IndexOf("private void ActivateSidebarItem(", key, StringComparison.Ordinal);
        Assert.DoesNotContain("FocusStage", code[key..keyEnd], StringComparison.Ordinal);

        // The list keeps Enter, up/down and Delete, and does not swallow Space.
        Assert.Matches(new Regex(@"SidebarList\.IsKeyboardFocusWithin && e\.Key is Key\.Enter or Key\.Up or Key\.Down or Key\.Delete\)"), code);
        Assert.DoesNotMatch(new Regex(@"SidebarList\.IsKeyboardFocusWithin && e\.Key is [^)]*Key\.Space"), code);
    }
}
