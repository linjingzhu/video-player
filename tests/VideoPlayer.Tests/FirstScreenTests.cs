using System.Text.RegularExpressions;

namespace VideoPlayer.Tests;

// Answers: does the empty first screen carry the three ways to start, wired to the same handlers as the menu?
// Whether a newcomer finds them is for a person to judge.
public class FirstScreenTests
{
    [Fact]
    public void The_first_screen_offers_the_three_ways_to_start_wired_to_the_menu_handlers()
    {
        var xaml = RepoSources.Read(Path.Combine("src", "VideoPlayer.App", "MainWindow.xaml"));
        var start = xaml.IndexOf("x:Name=\"EmptyStageCover\"", StringComparison.Ordinal);
        var end = xaml.IndexOf("x:Name=\"OverlaySecondarySubtitle\"", start, StringComparison.Ordinal);
        Assert.True(start > 0 && end > start);
        var cover = xaml[start..end];

        // Below the tiles there is one more: the video that was stopped last (StartPageTests).
        Assert.Equal(4, Regex.Matches(cover, "<Button ").Count);
        Assert.Contains("Click=\"OpenFile_Click\"", cover, StringComparison.Ordinal);
        Assert.Contains("Click=\"OpenUrl_Click\"", cover, StringComparison.Ordinal);
        Assert.Contains("Click=\"YouTubeListSheet_Click\"", cover, StringComparison.Ordinal);
        foreach (var label in new[] { "파일 열기", "주소로 열기", "유튜브 목록" })
        {
            Assert.Contains($"AutomationProperties.Name=\"{label}\"", cover, StringComparison.Ordinal);
        }

        // Icons are the bundled Material Rounded ones and, for an address, the YouTube mark; one tile style for all three, scaled with the rest of the chrome.
        Assert.Equal(3, Regex.Matches(cover, "Style=\"\\{StaticResource SeriesOnStartTile\\}\"").Count);
        Assert.Equal(2, Regex.Matches(cover, "<local:MaterialIcon Data=\"\\{StaticResource Material\\.").Count);
        Assert.Contains("Fill=\"{StaticResource Brand.YouTube}\"", cover, StringComparison.Ordinal);
        var scale = RepoSources.Read(Path.Combine("src", "VideoPlayer.App", "MainWindow.UiScale.cs"));
        Assert.Contains("EmptyStartPanel", scale, StringComparison.Ordinal);

        // The same names as the 보기 menu and the YouTube sheet.
        Assert.Contains("Header=\"주소로 열기\"", xaml, StringComparison.Ordinal);
        var sheet = RepoSources.Read(Path.Combine("src", "VideoPlayer.App", "Sheets", "YouTubeListSheet.xaml"));
        Assert.Contains("Title=\"유튜브 목록\"", sheet, StringComparison.Ordinal);
    }

    [Fact]
    public void The_start_tile_has_a_hover_and_a_keyboard_focus_state()
    {
        var app = RepoSources.Read(Path.Combine("src", "VideoPlayer.App", "App.xaml"));
        var from = app.IndexOf("<Style x:Key=\"SeriesOnStartTile\"", StringComparison.Ordinal);
        var to = app.IndexOf("</Style>", from, StringComparison.Ordinal);
        Assert.True(from >= 0 && to > from);
        var style = app[from..to];

        Assert.Contains("Property=\"IsMouseOver\"", style, StringComparison.Ordinal);
        Assert.Contains("Property=\"IsKeyboardFocused\"", style, StringComparison.Ordinal);
    }
}
