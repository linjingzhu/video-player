using System.Globalization;
using System.Text.RegularExpressions;

namespace VideoPlayer.Tests;

// Answers: does the list sheet ask before it empties the list or stops an export, does every title get looked up once, and does it keep the
// shape, contrast and hit sizes of the rest of the app? They read the source; closing and the look are checked by the picture tour.
public class YouTubeListSheetRulesTests
{
    private static string Read(string file) => RepoSources.Read(Path.Combine("src", "VideoPlayer.App", file));

    private static string Code() => Read(Path.Combine("Sheets", "YouTubeListSheet.xaml.cs"));

    private static string Sheet() => Read(Path.Combine("Sheets", "YouTubeListSheet.xaml"));

    private static string Theme() => Read(Path.Combine("Sheets", "YouTubeSheetTheme.xaml"));

    private static string Between(string text, string from, string to)
    {
        var start = text.IndexOf(from, StringComparison.Ordinal);
        Assert.True(start >= 0, from);
        var end = text.IndexOf(to, start + from.Length, StringComparison.Ordinal);
        Assert.True(end > start, to);
        return text[start..end];
    }

    // The opening tag of a named element.
    private static string Tag(string name) => Regex.Match(Sheet(), $"<[A-Za-z]+ x:Name=\"{name}\"[^>]*>").Value;

    private static string Style(string key) => Between(Theme(), $"<Style x:Key=\"{key}\"", "\n  </Style>");

    [Fact]
    public void Emptying_the_list_asks_and_every_other_message_takes_the_question_back()
    {
        var code = Code();
        Assert.Contains("ClearQuestion = \"한 번 더 누르면 유튜브 목록이 비워집니다. 되돌릴 수 없습니다.\";", code, StringComparison.Ordinal);

        var clear = Between(code, "private void Clear_Click(", "private void Close_Click(");
        var asked = clear.IndexOf("Say(ClearQuestion);", StringComparison.Ordinal);
        Assert.True(asked > 0 && asked < clear.IndexOf("_clearArmed = true;", StringComparison.Ordinal));
        Assert.True(clear.IndexOf("return;", asked, StringComparison.Ordinal) < clear.IndexOf("_session.ClearYouTubeList();", StringComparison.Ordinal));

        // One writer: whatever is said next disarms. The count of a running export is the exception, and the button is grey then.
        var say = Between(code, "private void Say(", "private void PrefillFromClipboard()");
        Assert.True(say.IndexOf("_clearArmed = false;", StringComparison.Ordinal) < say.IndexOf("StatusText.Text = text;", StringComparison.Ordinal));
        Assert.Equal(
            ["StatusText.Text = text;", "StatusText.Text = ExportText(done, total);"],
            Regex.Matches(code, "StatusText\\.Text = [^;]+;").Select(match => match.Value));

        // Actions without a message of their own: the keyboard leaves the button.
        Assert.Contains("ClearButton.LostKeyboardFocus += ", code, StringComparison.Ordinal);
    }

    [Fact]
    public void Closing_during_an_export_asks_once_for_every_way_to_close()
    {
        var code = Code();
        Assert.Contains("CloseQuestion = \"저장 중입니다. 한 번 더 닫으면 중단합니다.\";", code, StringComparison.Ordinal);
        Assert.Contains("$\"텍스트 저장 중… {done}/{total} · 창을 닫으면 중단됩니다\"", code, StringComparison.Ordinal);

        var closing = Between(code, "protected override void OnClosing(CancelEventArgs e)", "private void Title_MouseLeftButtonDown");
        Assert.Contains("if (_exporting && !_closeAsked)", closing, StringComparison.Ordinal);
        Assert.Contains("_closeAsked = true;", closing, StringComparison.Ordinal);
        Assert.Contains("e.Cancel = true;", closing, StringComparison.Ordinal);

        // An IsCancel button closes twice for one press and would answer the question itself; a held Esc, Alt+F4 or Enter would, too.
        Assert.DoesNotContain("IsCancel", Sheet(), StringComparison.Ordinal);
        Assert.Contains("private void Close_Click(object sender, RoutedEventArgs e) => Close();", code, StringComparison.Ordinal);
        var keys = Between(code, "protected override void OnPreviewKeyDown(", "protected override void OnClosing(");
        var held = keys.IndexOf("if (e.IsRepeat && (e.Key == Key.Escape || e.SystemKey == Key.F4 || (e.Key == Key.Enter && e.OriginalSource is Button)))", StringComparison.Ordinal);
        Assert.True(held > 0 && held < keys.IndexOf("Close();", StringComparison.Ordinal));
    }

    [Fact]
    public void Closing_the_player_ends_a_running_export_and_waits_for_its_files_to_go()
    {
        var code = Code();
        Assert.Contains("internal void CancelExport() => _cancel.Cancel();", code, StringComparison.Ordinal);
        Assert.Contains("ExportRun = run;", Between(code, "private async void Export_Click(", "private string ExportText("), StringComparison.Ordinal);

        // WPF closes the sheet only after the player's own closing is through; what the sheet itself cancels then comes too late for the wait.
        var player = RepoSources.MainWindowCode();
        Assert.Contains("_youTubeListSheet = sheet;", Between(player, "private void YouTubeListSheet_Click(", "sheet.ShowDialog()"), StringComparison.Ordinal);
        var closing = Between(player, "private void OnClosing(", "Task.WhenAll(ending)");
        Assert.Contains("_youTubeListSheet?.CancelExport();", closing, StringComparison.Ordinal);
        Assert.Contains("_youTubeListSheet?.ExportRun ?? Task.CompletedTask", closing, StringComparison.Ordinal);
    }

    [Fact]
    public void Titles_are_looked_up_until_every_video_was_tried_once_and_arrive_without_rebuilding_the_rows()
    {
        var code = Code();
        var fill = Between(code, "private async Task FillTitlesAsync()", "private async void Export_Click(");
        Assert.Contains("while (!_closed && _session.YouTubeList.Items.Where(AwaitsTitle)", fill, StringComparison.Ordinal);
        Assert.Contains("_titleTried.Add(id);", fill, StringComparison.Ordinal);
        Assert.Contains("RefreshTitles();", fill, StringComparison.Ordinal);
        Assert.DoesNotContain("RefreshList();", fill, StringComparison.Ordinal);
        Assert.Contains("YouTubeListSave.DisplayTitle(item, AwaitsTitle(item))", code, StringComparison.Ordinal);
        Assert.DoesNotContain("FileNameSanitizer", code, StringComparison.Ordinal);
    }

    [Fact]
    public void The_button_that_empties_the_list_is_as_wide_as_its_words_and_apart_from_the_others()
    {
        var footer = Between(Sheet(), "<DockPanel DockPanel.Dock=\"Bottom\"", "</DockPanel>");
        Assert.Contains("LastChildFill=\"False\"", footer[..footer.IndexOf('>', StringComparison.Ordinal)], StringComparison.Ordinal);
        Assert.Contains("DockPanel.Dock=\"Left\"", Tag("ClearButton"), StringComparison.Ordinal);
        foreach (var name in new[] { "CloseFooterButton", "OpenFolderButton", "ExportButton" })
        {
            Assert.Contains("DockPanel.Dock=\"Right\"", Tag(name), StringComparison.Ordinal);
        }
    }

    [Fact]
    public void The_row_buttons_are_28_wide_and_high_and_have_a_hover_and_a_tooltip()
    {
        var style = Style("YtIconButton");
        Assert.Contains("Property=\"Width\" Value=\"28\"", style, StringComparison.Ordinal);
        Assert.Contains("Property=\"Height\" Value=\"28\"", style, StringComparison.Ordinal);
        Assert.Contains("Property=\"IsMouseOver\"", style, StringComparison.Ordinal);
        // A hollow part of a button lets the click through; a transparent fill does not.
        Assert.Contains("Background=\"Transparent\"", style, StringComparison.Ordinal);

        var row = Between(Sheet(), "<DataTemplate>", "</DataTemplate>");
        Assert.Equal(2, Regex.Matches(row, "Style=\"\\{StaticResource YtIconButton\\}\"").Count);
        Assert.Contains("ToolTip=\"재생\"", row, StringComparison.Ordinal);
        Assert.Contains("ToolTip=\"목록에서 빼기\"", row, StringComparison.Ordinal);
    }

    [Fact]
    public void Corners_and_icons_use_the_steps_of_the_rest_of_the_app()
    {
        var both = Sheet() + Theme();
        Assert.Equal(["4", "8"], Regex.Matches(both, "CornerRadius=\"([0-9.]+)\"").Select(match => match.Groups[1].Value).Distinct().Order(StringComparer.Ordinal));
        Assert.Equal(["16"], Regex.Matches(both, "<local:MaterialIcon[^>]*? Width=\"([0-9]+)\"").Select(match => match.Groups[1].Value).Distinct());
    }

    [Theory]
    [InlineData("YtFocus", "YtButton")]
    [InlineData("YtIconFocus", "YtIconButton")]
    public void The_focus_ring_runs_parallel_to_the_corners_of_its_button(string ring, string button)
    {
        var face = Style(button);
        Assert.Contains($"Property=\"FocusVisualStyle\" Value=\"{{StaticResource {ring}}}\"", face, StringComparison.Ordinal);
        var corner = Number(face, "CornerRadius=\"([0-9.]+)\"");
        var drawn = Style(ring);
        var outside = Number(drawn, "Margin=\"-([0-9.]+)\"");
        var stroke = Number(drawn, "StrokeThickness=\"([0-9.]+)\"");
        Assert.True(outside >= stroke, "the ring must not lie on the button");
        Assert.Equal(corner + outside - (stroke / 2), Number(drawn, "RadiusX=\"([0-9.]+)\""));
        Assert.Equal(Number(drawn, "RadiusX=\"([0-9.]+)\""), Number(drawn, "RadiusY=\"([0-9.]+)\""));
    }

    [Fact]
    public void Hints_inside_the_fields_are_readable_and_the_link_box_shows_the_keyboard()
    {
        var sheet = Sheet();
        foreach (var name in new[] { "Placeholder", "EmptyText" })
        {
            Assert.Contains("Style=\"{StaticResource YtFieldHint}\"", Tag(name), StringComparison.Ordinal);
        }

        var hint = Regex.Match(Style("YtFieldHint"), "Property=\"Foreground\" Value=\"\\{DynamicResource ([A-Za-z]+)\\}\"").Groups[1].Value;
        var box = Regex.Match(sheet, "<Border [^>]*TabIndex=\"1\"[^>]*>").Value;
        var field = Regex.Match(box, "Background=\"\\{DynamicResource ([A-Za-z]+)\\}\"").Groups[1].Value;
        Assert.True(Contrast(Colour(hint), Colour(field)) >= 4.5, $"{hint} on {field}");

        Assert.Contains("Style=\"{StaticResource YtField}\"", box, StringComparison.Ordinal);
        // A local value would win over the style and the border would never change.
        Assert.DoesNotContain("BorderBrush=", box, StringComparison.Ordinal);
        Assert.Contains("Property=\"IsKeyboardFocusWithin\" Value=\"True\"", Style("YtField"), StringComparison.Ordinal);
    }

    [Fact]
    public void The_sheet_reads_its_messages_out()
    {
        var code = Code();
        Assert.Contains("AutomationProperties.LiveSetting=\"Polite\"", Tag("StatusText"), StringComparison.Ordinal);
        // The question before 목록 비우기 and before closing during a save was as grey as the hints.
        Assert.Contains("{StaticResource YtText}", Tag("StatusText"), StringComparison.Ordinal);
        Assert.Contains("AutomationEvents.LiveRegionChanged", code, StringComparison.Ordinal);
    }

    private static double Number(string text, string pattern)
    {
        var match = Regex.Match(text, pattern);
        Assert.True(match.Success, pattern);
        return double.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
    }

    // An app brush as RRGGBB, also when it takes its colour from the shared palette.
    private static string Colour(string brush)
    {
        var app = Read("App.xaml");
        var value = Regex.Match(app, $"<SolidColorBrush x:Key=\"{brush}\" Color=\"([^\"]+)\"/>").Groups[1].Value;
        var shared = Regex.Match(value, "^\\{StaticResource ([A-Za-z]+)\\}$");
        if (shared.Success)
        {
            value = Regex.Match(app, $"<Color x:Key=\"{shared.Groups[1].Value}\">([^<]+)</Color>").Groups[1].Value;
        }

        Assert.Matches("^#FF[0-9A-Fa-f]{6}$", value);
        return value[3..];
    }

    private static double Contrast(string a, string b)
    {
        static double Luminance(string hex)
        {
            double Channel(int at)
            {
                var v = Convert.ToInt32(hex.Substring(at, 2), 16) / 255.0;
                return v <= 0.03928 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
            }

            return (0.2126 * Channel(0)) + (0.7152 * Channel(2)) + (0.0722 * Channel(4));
        }

        var x = Luminance(a);
        var y = Luminance(b);
        return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05);
    }
}
