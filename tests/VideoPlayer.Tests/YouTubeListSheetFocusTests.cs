namespace VideoPlayer.Tests;

// Answers: does the list sheet keep keyboard focus when it rebuilds its rows, and does its count stay readable? (A real-app
// evaluator tabbed to a row's play button, a title arrived, the rows were rebuilt and focus fell back to the window.)
// The behaviour itself is checked on the running app; these pin the wiring so it is not lost.
public class YouTubeListSheetFocusTests
{
    [Fact]
    public void Rebuilding_the_rows_puts_keyboard_focus_back()
    {
        var code = RepoSources.Read(Path.Combine("src", "VideoPlayer.App", "Sheets", "YouTubeListSheet.xaml.cs"));
        var refresh = code.IndexOf("private void RefreshList()", StringComparison.Ordinal);
        Assert.True(refresh > 0);
        var body = code[refresh..Math.Min(code.Length, refresh + 1300)];
        Assert.True(body.IndexOf("FocusedRowButton()", StringComparison.Ordinal) < body.IndexOf("ItemList.ItemsSource = items;", StringComparison.Ordinal));
        Assert.True(body.IndexOf("ItemList.ItemsSource = items;", StringComparison.Ordinal) < body.IndexOf("RestoreRowFocus(focused)", StringComparison.Ordinal));
        // After the input queue: WPF re-checks focus there when the focused button is removed and would undo an earlier restore.
        Assert.Contains("DispatcherPriority.Background, new Action(() => RestoreRowFocus(focused))", body, StringComparison.Ordinal);
        Assert.Contains("ItemList.UpdateLayout();", code, StringComparison.Ordinal);
    }

    [Fact]
    public void The_video_count_sits_above_the_buttons_so_it_is_not_cut_off()
    {
        var xaml = RepoSources.Read(Path.Combine("src", "VideoPlayer.App", "Sheets", "YouTubeListSheet.xaml"));
        var at = xaml.IndexOf("x:Name=\"SummaryText\"", StringComparison.Ordinal);
        Assert.True(at > 0);
        var tag = xaml[(xaml.LastIndexOf('<', at))..xaml.IndexOf("/>", at, StringComparison.Ordinal)];
        Assert.Contains("DockPanel.Dock=\"Bottom\"", tag, StringComparison.Ordinal);
    }
}
