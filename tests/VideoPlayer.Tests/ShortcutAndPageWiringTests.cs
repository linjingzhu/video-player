namespace VideoPlayer.Tests;

/// <summary>Keys, drops and pages reach the same result as the menu rows. The window itself is not run here: these read the source.</summary>
public class ShortcutAndPageWiringTests
{
    private static string App(string file) => RepoSources.Read(Path.Combine("src", "VideoPlayer.App", file));

    private static string Between(string text, string from, string to)
    {
        var start = text.IndexOf(from, StringComparison.Ordinal);
        Assert.True(start >= 0, from);
        var end = text.IndexOf(to, start + from.Length, StringComparison.Ordinal);
        Assert.True(end > start, to);
        return text[start..end];
    }

    [Theory]
    [InlineData("case Key.R when StageVolumeKeyAllowed():", "ShowUnavailable(\"90도 회전\", \"rotate\")", "RotateQuarterTurn")]
    [InlineData("case Key.L when Keyboard.Modifiers == ModifierKeys.None:", "ShowUnavailable(\"반복 재생\", \"repeat\")", "TogglePlaybackLoop")]
    public void A_key_whose_menu_row_is_grey_says_why_instead_of_acting(string key, string reason, string action)
    {
        var before = Between(App("MainWindow.xaml.cs"), key, action);
        Assert.Contains("!_session.Engine.IsOpen", before, StringComparison.Ordinal);
        Assert.Contains(reason, before, StringComparison.Ordinal);
    }

    [Fact]
    public void The_capture_key_uses_the_same_condition_as_the_capture_row()
    {
        var open = Between(App("MainWindow.Capture.cs"), "private void OpenCaptureSheet()", "_session.OpenCaptureSheet()");
        Assert.Contains("if (!_session.CanCapture)", open, StringComparison.Ordinal);
        Assert.Contains("ShowUnavailable(\"연속 캡처\", \"capture\")", open, StringComparison.Ordinal);
        Assert.Contains("SetMenuEnabled(menu, \"capture\", _session.CanCapture)", App("MainWindow.xaml.cs"), StringComparison.Ordinal);
    }

    [Fact]
    public void The_series_lists_get_their_own_keys_before_the_player_shortcuts()
    {
        var keys = Between(App("MainWindow.xaml.cs"), "private void OnPreviewKeyDown", "switch (e.Key)");
        Assert.Contains("SeriesPage.OwnsKey(e.Key)", keys, StringComparison.Ordinal);
        Assert.Contains("PreviewKeyDown=\"SeriesGrid_KeyDown\"", App("SeriesPage.xaml"), StringComparison.Ordinal);
        var enter = Between(App("SeriesPage.xaml.cs"), "private void SeriesGrid_KeyDown", "private SeriesSeason? FindSeason");
        Assert.Contains("EpisodeActivated?.Invoke(this, item)", enter, StringComparison.Ordinal);
    }

    [Fact]
    public void The_refresh_timer_does_not_replace_unchanged_episode_rows()
        => Assert.Contains("shown.SequenceEqual(items)", App("SeriesPage.xaml.cs"), StringComparison.Ordinal);

    [Fact]
    public void The_series_page_is_never_locked_as_a_whole()
        => Assert.DoesNotContain("SeriesPage.IsEnabled", RepoSources.MainWindowCode(), StringComparison.Ordinal);

    [Fact]
    public void Dropped_paths_and_command_line_paths_end_on_the_page_that_shows_them()
    {
        var window = App("MainWindow.xaml.cs");
        Assert.Contains("OpenPaths(files)", window, StringComparison.Ordinal);
        Assert.Contains("OpenPaths(paths)", window, StringComparison.Ordinal);
        var open = Between(App("MainWindow.SeriesPage.cs"), "private void OpenPaths", "private void SeriesBack_Click");
        Assert.Contains("ShowSeriesPage()", open, StringComparison.Ordinal);
        Assert.Contains("ShowMainPage()", open, StringComparison.Ordinal);
    }

    [Fact]
    public void A_missing_recent_file_is_not_removed_silently()
        => Assert.Contains("RecentFilesMenu.MissingRemoved", App("RecentFilesMenu.cs"), StringComparison.Ordinal);
}
