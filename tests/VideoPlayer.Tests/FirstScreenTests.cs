using System.Text.RegularExpressions;

namespace VideoPlayer.Tests;

// Answers: does the empty first screen carry the three ways to start, wired to the same handlers as the menu?
// Whether a newcomer finds them is for a person to judge.
public class FirstScreenTests
{
    [Fact]
    public void Empty_stage_offers_file_address_and_youtube_list_without_the_menu()
    {
        var xaml = RepoSources.Read(Path.Combine("src", "VideoPlayer.App", "MainWindow.xaml"));
        var start = xaml.IndexOf("x:Name=\"EmptyStageCover\"", StringComparison.Ordinal);
        var end = xaml.IndexOf("</Border>", start, StringComparison.Ordinal);
        Assert.True(start > 0 && end > start);
        var cover = xaml[start..end];

        Assert.Contains("Click=\"OpenFile_Click\" Content=\"파일 열기\"", cover, StringComparison.Ordinal);
        Assert.Matches(new Regex("Click=\"OpenUrl_Click\" Content=\"주소로 열기\""), cover);
        Assert.Matches(new Regex("Click=\"YouTubeListSheet_Click\" Content=\"유튜브 목록\""), cover);

        // The address button keeps the menu's name; the list button keeps the sheet's title.
        Assert.Contains("Header=\"주소로 열기\"", xaml, StringComparison.Ordinal);
        var sheet = RepoSources.Read(Path.Combine("src", "VideoPlayer.App", "Sheets", "YouTubeListSheet.xaml"));
        Assert.Contains("Title=\"유튜브 목록\"", sheet, StringComparison.Ordinal);
    }

    // A TextBlock made by a ContentPresenter takes the global TextBlock style (light text), so a button that fills with
    // the silver accent has to paint its own label; with the default presenter the "파일 열기" label was white on silver (1.5 : 1).
    [Fact]
    public void The_big_open_button_paints_its_own_dark_label_on_the_silver_fill()
    {
        var app = RepoSources.Read(Path.Combine("src", "VideoPlayer.App", "App.xaml"));
        var from = app.IndexOf("<Style x:Key=\"SeriesOnEmptyOpenButton\"", StringComparison.Ordinal);
        var to = app.IndexOf("</Style>", from, StringComparison.Ordinal);
        Assert.True(from >= 0 && to > from);
        var style = app[from..to];

        Assert.Contains("<Setter Property=\"Foreground\" Value=\"#FF1C1C1E\"/>", style, StringComparison.Ordinal);
        Assert.Contains("<TextBlock Text=\"{TemplateBinding Content}\" Foreground=\"{TemplateBinding Foreground}\"", style, StringComparison.Ordinal);
        Assert.DoesNotContain("<ContentPresenter", style, StringComparison.Ordinal);
    }
}
