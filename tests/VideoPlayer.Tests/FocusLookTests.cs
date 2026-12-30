using System.Text.RegularExpressions;

namespace VideoPlayer.Tests;

// Answers: do the styles follow the written focus rule? How the result looks is judged by eye from screenshots.
public class FocusLookTests
{
    [Theory]
    [InlineData("SeriesOnSeekSlider")]
    [InlineData("SeriesOnVolumeSlider")]
    public void A_slider_shows_keyboard_focus_by_lightening_its_fill_and_never_with_a_border(string key)
    {
        var block = StyleBlock(key);
        Assert.Contains("<Setter Property=\"FocusVisualStyle\" Value=\"{x:Null}\"/>", block, StringComparison.Ordinal);
        Assert.Contains("<Trigger Property=\"IsKeyboardFocused\" Value=\"True\">", block, StringComparison.Ordinal);
        Assert.Contains("SeriesOnFocusFillBrush", block, StringComparison.Ordinal);
        Assert.Contains("RelativeSource={RelativeSource AncestorType=Slider}", block, StringComparison.Ordinal);
        Assert.DoesNotContain("BorderThickness", block, StringComparison.Ordinal);
        Assert.DoesNotContain("<Thumb Width=\"8", block, StringComparison.Ordinal);
        Assert.Contains("CornerRadius=\"0\"", block, StringComparison.Ordinal);
        Assert.DoesNotContain("CornerRadius=\"2\"", block, StringComparison.Ordinal);
    }

    [Fact]
    public void A_focused_menu_row_and_a_checked_one_do_not_share_a_fill()
    {
        var app = Read(Path.Combine("src", "VideoPlayer.App", "App.xaml"));
        // Only the checked trigger's own block counts; a checked row now has no fill at all (empty), which differs from any hover fill.
        var checkedBlock = Regex.Match(app, "<Trigger Property=\"IsChecked\" Value=\"True\">.*?</Trigger>", RegexOptions.Singleline).Value;
        var checkedFill = Regex.Match(checkedBlock, "Property=\"Background\" Value=\"(#[0-9A-Fa-f]+|\\{StaticResource [A-Za-z]+\\})\"").Groups[1].Value;
        var highlightFill = Regex.Match(app, "<Condition Property=\"IsHighlighted\" Value=\"True\"/>.*?Property=\"Background\" Value=\"(#[0-9A-Fa-f]+|\\{StaticResource [A-Za-z]+\\})\"", RegexOptions.Singleline).Groups[1].Value;
        Assert.False(string.IsNullOrEmpty(checkedBlock));
        Assert.False(string.IsNullOrEmpty(highlightFill));
        Assert.NotEqual(checkedFill, highlightFill);
    }

    [Fact]
    public void Readme_and_the_local_rules_record_the_slider_focus_rule()
    {
        var readme = Read("README.md");
        Assert.DoesNotContain("keyboard focus uses a contrasting outline on controls and gauges", readme, StringComparison.Ordinal);
        Assert.Contains("the track turns lighter while the slider has focus, the filled part most", readme, StringComparison.Ordinal);
        Assert.Contains("Keyboard focus on a slider (seek, volume) is never a border", Read(Path.Combine(".ai", "PROJECT_CONTEXT.md")), StringComparison.Ordinal);
    }

    private static string StyleBlock(string key)
    {
        var app = Read(Path.Combine("src", "VideoPlayer.App", "App.xaml"));
        var from = app.IndexOf($"<Style x:Key=\"{key}\"", StringComparison.Ordinal);
        Assert.True(from >= 0, key);
        var to = app.IndexOf("</Style>", from, StringComparison.Ordinal);
        return app[from..to];
    }

    private static string Read(string relative)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, relative);
            if (File.Exists(candidate))
            {
                return File.ReadAllText(candidate);
            }

            dir = dir.Parent;
        }

        throw new FileNotFoundException(relative);
    }
}

// Answers: is the focus-return and sidebar-key wiring present? Whether it feels right with a real mouse is not answered here.
public class FocusReturnTests
{
    [Fact]
    public void A_mouse_click_on_a_chrome_button_returns_focus_to_the_stage_but_a_key_press_does_not()
    {
        var focus = Read(Path.Combine("src", "VideoPlayer.App", "MainWindow.Focus.cs"));
        Assert.Contains("PreviewMouseLeftButtonDown", focus, StringComparison.Ordinal);
        Assert.Contains("ButtonBase.ClickEvent", focus, StringComparison.Ordinal);
        Assert.Contains("if (!_mouseDrivenChromeClick)", focus, StringComparison.Ordinal);
        Assert.Contains("Keyboard.Focus(this)", focus, StringComparison.Ordinal);
        // The sheets are no exception: a chip that kept the focus took the Enter that is meant to save.
        foreach (var sheet in new[] { "ClipOverlay", "CaptureSheet", "JumpSecondsOverlay", "SubtitleSheet" })
        {
            Assert.DoesNotContain(sheet, focus, StringComparison.Ordinal);
        }

        Assert.Contains("ReturnFocusAfterMouseOnGauge(SeekSlider);", focus, StringComparison.Ordinal);
        Assert.Contains("ReturnFocusAfterMouseOnGauge(VolumeSlider);", focus, StringComparison.Ordinal);
        Assert.Contains("InitializeFocusRules();", Read(Path.Combine("src", "VideoPlayer.App", "MainWindow.xaml.cs")), StringComparison.Ordinal);
    }

    [Fact]
    public void The_sidebar_opens_with_P_takes_focus_and_Escape_closes_it_and_the_quick_menu_returns_focus()
    {
        var code = Read(Path.Combine("src", "VideoPlayer.App", "MainWindow.xaml.cs"));
        Assert.Contains("=> _session.Shell.Sidebar.Open && (SidebarPanel.IsKeyboardFocusWithin || SidebarToggle.IsKeyboardFocused);", code, StringComparison.Ordinal);
        Assert.Contains("case Key.Escape when PlaylistHasKeyboard:", code, StringComparison.Ordinal);
        Assert.Contains("case Key.P when Keyboard.Modifiers == ModifierKeys.None:", code, StringComparison.Ordinal);
        Assert.Contains("OpenSidebarWithFocus()", code, StringComparison.Ordinal);
        Assert.Contains("FocusStage();", Read(Path.Combine("src", "VideoPlayer.App", "MainWindow.QuickMenu.cs")), StringComparison.Ordinal);
    }

    private static string Read(string relative)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, relative);
            if (File.Exists(candidate))
            {
                return File.ReadAllText(candidate);
            }

            dir = dir.Parent;
        }

        throw new FileNotFoundException(relative);
    }
}
