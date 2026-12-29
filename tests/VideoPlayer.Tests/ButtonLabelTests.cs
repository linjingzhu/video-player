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
    [InlineData("ClipOnAccentBrush", "ClipAccentBrush")]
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
    [InlineData("<Style x:Key=\"ClipSheetButton\" TargetType=\"Button\"", "<Style x:Key=\"ClipSaveButton\"")]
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

    [Fact]
    public void The_ping_pong_toggle_has_its_own_column_and_a_dark_label_when_on()
    {
        var xaml = RepoSources.Read(Path.Combine("src", "VideoPlayer.App", "MainWindow.xaml"));
        var at = xaml.IndexOf("x:Name=\"ClipPingPongToggle\"", StringComparison.Ordinal);
        var tag = xaml[at..xaml.IndexOf("/>", at, StringComparison.Ordinal)];
        Assert.Contains("Grid.Column=\"1\"", tag, StringComparison.Ordinal);

        var code = RepoSources.Read(Path.Combine("src", "VideoPlayer.App", "MainWindow.Clip.cs"));
        Assert.Contains("ClipPingPongToggle.Foreground", code, StringComparison.Ordinal);
        Assert.Contains("\"ClipOnAccentBrush\"", code, StringComparison.Ordinal);
    }
}
