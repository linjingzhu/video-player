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

    // A submenu is a popup of its own: a long list of chapters or subtitles was cut at the edge of the screen.
    [Fact]
    public void A_submenu_scrolls_instead_of_clipping()
        => Assert.Matches(new Regex(@"<Popup x:Name=""PART_Popup"".*<ScrollViewer[^>]*VerticalScrollBarVisibility=""Auto""[^>]*>\s*<StackPanel IsItemsHost=""True""", RegexOptions.Singleline), MenuItemStyle());

    // Answers: does every divider of a menu get the faint line of the others? WPF looks a menu's divider up by this key only, so with a style
    // for plain separators the menus made in code had lines of #D7D7D7. Each menu measures its own check column for its dividers; that the
    // line really starts where the names start is measured in the running app (ScreenProbe).
    [Fact]
    public void Every_menu_divider_is_a_faint_line_that_starts_at_the_names()
    {
        var xaml = RepoSources.Read(Path.Combine("src", "VideoPlayer.App", "App.xaml"));
        Assert.DoesNotContain("<Style TargetType=\"Separator\">", xaml, StringComparison.Ordinal);
        var start = xaml.IndexOf("<Style x:Key=\"{x:Static MenuItem.SeparatorStyleKey}\" TargetType=\"Separator\">", StringComparison.Ordinal);
        var end = xaml.IndexOf("</Style>", Math.Max(0, start), StringComparison.Ordinal);
        Assert.True(start > 0 && end > start);
        var style = xaml[start..end];

        Assert.Contains("<Setter Property=\"Background\" Value=\"{StaticResource SkinABorderBrush}\"/>", style, StringComparison.Ordinal);
        Assert.Contains("<FrameworkElement Width=\"{Binding Tag, RelativeSource={RelativeSource AncestorType=StackPanel}}\"/>", style, StringComparison.Ordinal);
        Assert.Equal(2, Regex.Matches(xaml, @"<Border x:Name=""Checks""/>.*?<StackPanel IsItemsHost=""True""[^>]*Tag=""\{Binding ActualWidth, ElementName=Checks\}""", RegexOptions.Singleline).Count);
    }

    // Answers: does a file called "a_b" keep its underscore, and does a grey row show the tooltip that says why?
    [Fact]
    public void A_menu_row_keeps_underscores_and_a_grey_one_shows_its_tooltip()
    {
        var style = MenuItemStyle();
        Assert.DoesNotContain("RecognizesAccessKey=\"True\"", style, StringComparison.Ordinal);
        Assert.Contains("<Setter Property=\"ToolTipService.ShowOnDisabled\" Value=\"True\"/>", style, StringComparison.Ordinal);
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
