using System.Text.RegularExpressions;

namespace VideoPlayer.Tests;

// Answers: is the label of a button that is filled with the silver accent dark enough to read, and is every row of the
// clip sheet laid out in its own cell? The app-wide white TextBlock style used to paint a text label white on the silver
// fill (about 1.5:1) in the 구간 저장 "저장", the capture "시작", the skip-seconds "확인" and the selected capture format.
// Source-text and arithmetic only; how it looks is for a person (or a real-screen capture) to judge.
public class ButtonLabelTests
{
    private static string App() => RepoSources.Read(Path.Combine("src", "VideoPlayer.App", "App.xaml"));

    private static double Luminance(string hex)
    {
        double Channel(int at)
        {
            var v = Convert.ToInt32(hex.Substring(at, 2), 16) / 255.0;
            return v <= 0.03928 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
        }

        return 0.2126 * Channel(0) + 0.7152 * Channel(2) + 0.0722 * Channel(4);
    }

    private static double Contrast(string a, string b)
    {
        var x = Luminance(a);
        var y = Luminance(b);
        return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05);
    }

    private static string Brush(string app, string key)
    {
        var m = Regex.Match(app, $"<SolidColorBrush x:Key=\"{key}\" Color=\"#FF([0-9A-Fa-f]{{6}})\"/>");
        if (m.Success)
        {
            return m.Groups[1].Value;
        }

        // A brush that takes its colour from the shared palette resolves to that colour.
        var shared = Regex.Match(app, $"<SolidColorBrush x:Key=\"{key}\" Color=\"\\{{StaticResource ([A-Za-z]+)\\}}\"/>");
        Assert.True(shared.Success, key);
        var color = Regex.Match(app, $"<Color x:Key=\"{shared.Groups[1].Value}\">#FF([0-9A-Fa-f]{{6}})</Color>");
        Assert.True(color.Success, shared.Groups[1].Value);
        return color.Groups[1].Value;
    }

    [Theory]
    [InlineData("JumpOnAccentBrush", "JumpAccentBrush")]
    [InlineData("CaptureOnAccentBrush", "CaptureAccentBrush")]
    public void A_label_on_the_silver_accent_is_readable(string onAccent, string accent)
    {
        var app = App();
        Assert.True(Contrast(Brush(app, onAccent), Brush(app, accent)) >= 4.5, $"{onAccent} on {accent}");
    }

    [Fact]
    public void Headings_and_the_scroll_bar_can_be_seen_on_the_playlist_panel()
    {
        var app = App();
        var panel = Brush(app, "SeriesOnPanelBrush");
        Assert.True(Contrast(Brush(app, "SeriesOnSecondaryBrush"), panel) >= 4.5, "heading");
        // A part of a control needs 3:1 (WCAG 1.4.11).
        var thumb = Regex.Match(app[app.IndexOf("<Style TargetType=\"ScrollBar\">", StringComparison.Ordinal)..], "x:Name=\"ThumbBorder\" Background=\"{StaticResource ([A-Za-z]+)}\"");
        Assert.True(Contrast(Brush(app, thumb.Groups[1].Value), panel) >= 3, "scroll bar");
    }

    [Theory]
    [InlineData("<ControlTemplate x:Key=\"AccentActionTemplate\" TargetType=\"Button\">", "</ControlTemplate>")]
    [InlineData("<Style x:Key=\"CaptureSheetButton\" TargetType=\"Button\"", "<Style x:Key=\"CaptureStepperButton\"")]
    [InlineData("<Style x:Key=\"CaptureFormatButton\" TargetType=\"Button\"", "<Style x:Key=\"ClipSheetButton\"")]
    [InlineData("<Style x:Key=\"ClipSheetButton\" TargetType=\"Button\"", "<Style x:Key=\"ClipStepperButton\"")]
    public void A_button_face_that_can_be_silver_paints_its_text_in_the_buttons_own_colour(string from, string to)
    {
        var app = App();
        var start = app.IndexOf(from, StringComparison.Ordinal);
        var end = app.IndexOf(to, start + from.Length, StringComparison.Ordinal);
        Assert.True(start > 0 && end > start, from);
        var block = app[start..end];

        Assert.Contains("<ContentPresenter.Resources>", block, StringComparison.Ordinal);
        Assert.Matches(new Regex(@"<Style TargetType=""TextBlock"">\s*<Setter Property=""Foreground"" Value=""\{Binding Foreground, RelativeSource=\{RelativeSource AncestorType=Button\}\}""/>"), block);
    }

    [Theory]
    [InlineData("CaptureSheetButton")]
    [InlineData("ClipSheetButton")]
    [InlineData("JumpSheetButton")]
    public void The_outline_of_a_sheet_button_can_be_told_from_the_panel(string style)
    {
        // The hairline colour that used to be here is 1.5:1 against the panel; this one is 3.8:1.
        var app = App();
        var start = app.IndexOf($"<Style x:Key=\"{style}\"", StringComparison.Ordinal);
        Assert.True(start > 0, style);
        var setters = app[start..app.IndexOf("<Setter Property=\"Template\"", start, StringComparison.Ordinal)];
        Assert.Contains("<Setter Property=\"BorderBrush\" Value=\"{StaticResource SkinAOutlineBrush}\"/>", setters, StringComparison.Ordinal);
    }

    [Fact]
    public void The_ping_pong_toggle_has_its_own_column()
    {
        var xaml = RepoSources.Read(Path.Combine("src", "VideoPlayer.App", "MainWindow.xaml"));
        var at = xaml.IndexOf("x:Name=\"ClipPingPongToggle\"", StringComparison.Ordinal);
        var tag = xaml[at..xaml.IndexOf("/>", at, StringComparison.Ordinal)];
        Assert.Contains("Grid.Column=\"1\"", tag, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("FormatPng")]
    [InlineData("FormatJpg")]
    [InlineData("FormatWebp")]
    [InlineData("CaptureUnitFrames")]
    [InlineData("CaptureUnitSeconds")]
    [InlineData("ClipFormatCopy")]
    [InlineData("ClipFormatExact")]
    [InlineData("ClipFormatWebp")]
    [InlineData("ClipFormatGif")]
    [InlineData("ClipPingPongToggle")]
    public void Every_option_chip_has_one_style_whose_hover_leaves_the_fill_alone(string chip)
    {
        // Seen in the running app: 핑퐁 켬 lost its silver fill under the pointer and kept the dark label, 1.26:1.
        var xaml = RepoSources.Read(Path.Combine("src", "VideoPlayer.App", "MainWindow.xaml"));
        var at = xaml.IndexOf($"x:Name=\"{chip}\"", StringComparison.Ordinal);
        Assert.True(at > 0, chip);
        Assert.Contains("Style=\"{StaticResource CaptureFormatButton}\"", xaml[at..xaml.IndexOf("/>", at, StringComparison.Ordinal)], StringComparison.Ordinal);

        var app = App();
        var style = app[app.IndexOf("<Style x:Key=\"CaptureFormatButton\"", StringComparison.Ordinal)..app.IndexOf("<Style x:Key=\"ClipSheetButton\"", StringComparison.Ordinal)];
        Assert.DoesNotContain("Property=\"Background\"", style, StringComparison.Ordinal);
    }

    [Fact]
    public void One_method_paints_the_chosen_chip_and_its_label_is_dark()
    {
        var capture = RepoSources.Read(Path.Combine("src", "VideoPlayer.App", "MainWindow.Capture.cs"));
        var start = capture.IndexOf("private static void StyleChip(", StringComparison.Ordinal);
        Assert.True(start > 0);
        var body = capture[start..capture.IndexOf("private void CaptureMenu_Click", start, StringComparison.Ordinal)];
        Assert.Contains("chip.Background = Tokens.Brush(\"CaptureAccentBrush\");", body, StringComparison.Ordinal);
        Assert.Contains("chip.Foreground = Tokens.Brush(\"CaptureOnAccentBrush\");", body, StringComparison.Ordinal);

        var clip = RepoSources.Read(Path.Combine("src", "VideoPlayer.App", "MainWindow.Clip.cs"));
        Assert.Contains("StyleChip(ClipPingPongToggle, clip.PingPongSpokenName, clip.PingPongOn);", clip, StringComparison.Ordinal);
        Assert.DoesNotContain("ClipPingPongToggle.Background", clip, StringComparison.Ordinal);
    }
}
