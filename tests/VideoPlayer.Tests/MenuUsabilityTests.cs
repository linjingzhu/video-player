using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace VideoPlayer.Tests;

// Answers: is the 보기 menu short enough, does every row that acts carry a handler, and does each quick-menu tile reach its action?
// Read from the source; where the menus land on screen needs the running app.
public class MenuUsabilityTests
{
    private static readonly XNamespace Wpf = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";

    private static string App(string file) => RepoSources.Read("src/VideoPlayer.App/" + file).Replace("\r\n", "\n");

    private static XElement Menu() => XDocument.Parse(App("MainWindow.xaml")).Descendants(Wpf + "ContextMenu").Single();

    [Fact]
    public void The_top_level_stays_short_and_every_leaf_acts()
    {
        Assert.InRange(Menu().Elements(Wpf + "MenuItem").Count(), 1, 29);
        string[] filledInCode = ["recent", "youtubeSaved", "chapters", "audio"];
        var dead = Menu().Descendants(Wpf + "MenuItem")
            .Where(item => !item.Elements(Wpf + "MenuItem").Any()
                           && item.Attribute("Click") is null
                           && !filledInCode.Contains((string?)item.Attribute("Tag")))
            .Select(item => (string?)item.Attribute("Header"));
        Assert.Empty(dead);
    }

    [Fact]
    public void Rows_pressed_repeatedly_keep_the_menu_open()
    {
        var staying = Menu().Descendants(Wpf + "MenuItem")
            .Where(item => (string?)item.Attribute("StaysOpenOnClick") == "True")
            .Select(item => (string?)item.Attribute("Tag"));
        Assert.Equal(["skipBack", "skipForward", "speed:0.5", "speed:1", "speed:1.25", "speed:1.5", "speed:2"], staying);
    }

    [Fact]
    public void Capture_and_clip_are_grey_until_a_video_is_open()
    {
        var code = App("MainWindow.xaml.cs");
        Assert.Contains("SetMenuEnabled(menu, \"capture\", _session.CanCapture);", code, StringComparison.Ordinal);
        Assert.Contains("SetMenuEnabled(menu, \"clip\", _session.Engine.IsOpen && !_session.IsUrlSource);", code, StringComparison.Ordinal);
    }

    [Fact]
    public void Every_quick_tile_has_an_action_and_stands_in_enum_order()
    {
        var panel = App("QuickMenuPanel.xaml.cs");
        var actions = Regex.Match(panel, @"enum QuickMenuAction\s*\{([^}]*)\}").Groups[1].Value
            .Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(7, actions.Length);

        var tiles = XDocument.Parse(App("QuickMenuPanel.xaml")).Descendants(Wpf + "Button")
            .Where(button => (string?)button.Attribute("Click") == "Tile_Click")
            .OrderBy(button => (int?)button.Attribute("Grid.Column") ?? 0)
            .Select(button => (string?)button.Attribute("Tag"));
        Assert.Equal(actions, tiles);

        var menu = App("MainWindow.QuickMenu.cs");
        Assert.All(actions, action => Assert.Contains($"case QuickMenuAction.{action}:", menu, StringComparison.Ordinal));
    }

    [Fact]
    public void Quick_follow_up_menus_do_not_hang_on_the_button_that_hides()
    {
        var menu = App("MainWindow.QuickMenu.cs");
        Assert.DoesNotContain("PlacementTarget = QuickMenuButton", menu, StringComparison.Ordinal);
        Assert.Contains("_quickActionMenu is { IsOpen: true }", App("ShellMenuHooks.cs"), StringComparison.Ordinal);
        Assert.Equal(2, Regex.Matches(menu, @"ShowCaptionsForChoice\(secondary\);").Count);
    }
}
