using System.Text.RegularExpressions;

namespace VideoPlayer.Tests;

// Answers: can the long view menu still be reached to its last item when the popup is shorter than its content?
// Seen at 166 % scale on a 2160 px screen: WPF capped the popup at 1252 px and the last item ("프로그램 종료")
// was cut off with no way to scroll. Whether it looks right on another screen is for a person to judge.
public class MenuFitTests
{
    [Fact]
    public void The_context_menu_template_scrolls_instead_of_clipping()
    {
        var xaml = RepoSources.Read(Path.Combine("src", "VideoPlayer.App", "App.xaml"));
        var start = xaml.IndexOf("<Style TargetType=\"ContextMenu\">", StringComparison.Ordinal);
        var end = xaml.IndexOf("<Style TargetType=\"MenuItem\">", start, StringComparison.Ordinal);
        Assert.True(start > 0 && end > start);
        var style = xaml[start..end];

        // The items host sits inside a ScrollViewer, so an item below the popup's edge can be scrolled to.
        Assert.Matches(new Regex(@"<ScrollViewer[^>]*VerticalScrollBarVisibility=""Auto""[^>]*>\s*<StackPanel IsItemsHost=""True"""), style);
    }
}
