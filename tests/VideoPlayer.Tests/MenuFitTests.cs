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

    private static string MenuItemStyle()
    {
        var xaml = RepoSources.Read(Path.Combine("src", "VideoPlayer.App", "App.xaml"));
        var start = xaml.IndexOf("<Style TargetType=\"MenuItem\">", StringComparison.Ordinal);
        var end = xaml.IndexOf("</Style>", start, StringComparison.Ordinal);
        Assert.True(start > 0 && end > start);
        return xaml[start..end];
    }

    // Answers: can the row under the pointer be told from the rows that are merely checked? Measured on the real colours:
    // the old checked fill (silver at 19 %) and the hover fill both sat at about 1.5:1 against the menu, so four checked rows
    // looked like four highlighted ones. A picture of the open menu still has to be looked at by a person.
    [Fact]
    public void A_checked_menu_row_shows_a_check_mark_and_no_fill()
    {
        var style = MenuItemStyle();
        var start = style.IndexOf("<Trigger Property=\"IsChecked\" Value=\"True\">", StringComparison.Ordinal);
        var end = style.IndexOf("</Trigger>", start, StringComparison.Ordinal);
        Assert.True(start > 0 && end > start);
        var block = style[start..end];

        Assert.Contains("TargetName=\"Check\" Property=\"Visibility\" Value=\"Visible\"", block, StringComparison.Ordinal);
        Assert.DoesNotContain("Property=\"Background\"", block, StringComparison.Ordinal);
    }

    // Answers: is the reason a disabled row prints (for example "영상을 먼저 여세요") still readable? It was dimmed together
    // with the row to about 3.7:1; it is now #AEAEB2 on the menu colour, about 6.3:1.
    [Fact]
    public void A_disabled_menu_row_dims_its_name_but_keeps_the_reason_readable()
    {
        var style = MenuItemStyle();
        var start = style.IndexOf("<Trigger Property=\"IsEnabled\" Value=\"False\">", StringComparison.Ordinal);
        var end = style.IndexOf("</Trigger>", start, StringComparison.Ordinal);
        Assert.True(start > 0 && end > start);
        var block = style[start..end];

        Assert.DoesNotContain("<Setter Property=\"Opacity\"", block, StringComparison.Ordinal);
        Assert.Contains("TargetName=\"Label\" Property=\"Opacity\" Value=\"0.55\"", block, StringComparison.Ordinal);
        Assert.Contains("TargetName=\"Hint\" Property=\"Opacity\" Value=\"1\"", block, StringComparison.Ordinal);
        Assert.Contains("TargetName=\"Hint\" Property=\"Foreground\" Value=\"{StaticResource SkinAPressedAccentBrush}\"", block, StringComparison.Ordinal);
    }
}
