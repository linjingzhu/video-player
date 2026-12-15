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
        var checkedFill = Regex.Match(app, "<Trigger Property=\"IsChecked\" Value=\"True\">.*?Property=\"Background\" Value=\"(#[0-9A-Fa-f]+)\"", RegexOptions.Singleline).Groups[1].Value;
        var highlightFill = Regex.Match(app, "<Condition Property=\"IsHighlighted\" Value=\"True\"/>.*?Property=\"Background\" Value=\"(#[0-9A-Fa-f]+)\"", RegexOptions.Singleline).Groups[1].Value;
        Assert.False(string.IsNullOrEmpty(checkedFill));
        Assert.False(string.IsNullOrEmpty(highlightFill));
        Assert.NotEqual(checkedFill, highlightFill);
    }

    [Fact]
    public void Readme_and_the_local_rules_record_the_slider_focus_rule()
    {
        var readme = Read("README.md");
        Assert.DoesNotContain("keyboard focus uses a contrasting outline on controls and gauges", readme, StringComparison.Ordinal);
        Assert.Contains("filled part of the track turns a lighter green", readme, StringComparison.Ordinal);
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
