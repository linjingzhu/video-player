namespace VideoPlayer.Tests;

// Answers: do the playlist's rows, keys and pictures keep the person's place while the list is made again? Source text only; the
// picture tour presses the keys in the real window.
public class PlaylistPanelTests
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

    [Fact]
    public void Only_a_double_click_on_a_row_plays_something()
    {
        // The scroll bar and the empty space below the rows are part of a list too.
        var playlist = Between(App("MainWindow.xaml.cs"), "private void Sidebar_Activate(", "ActivateSidebarItem();");
        Assert.Contains("FindParent<ListBoxItem>(source) is null", playlist, StringComparison.Ordinal);
        var episodes = Between(App("SeriesPage.xaml.cs"), "private void SeriesGrid_Activate(", "EpisodeActivated?.Invoke(");
        Assert.Contains("ItemsControl.ContainerFromElement(SeriesGrid, source) is DataGridRow", episodes, StringComparison.Ordinal);
    }

    [Fact]
    public void The_offer_over_an_emptied_list_is_there_again_when_the_panel_opens_again()
    {
        var closed = Between(App("MainWindow.xaml.cs"), "private void BindSidebar()", "if (!_session.CanUndoRemoval)");
        Assert.Contains("if (!_session.Shell.Sidebar.Open)", closed, StringComparison.Ordinal);
        Assert.DoesNotContain("HideUndoBar", closed, StringComparison.Ordinal);
    }

    [Fact]
    public void The_offer_over_an_emptied_list_goes_once_the_list_has_a_row_again()
    {
        var fill = Between(App("MainWindow.xaml.cs"), "ClearPlaylistButton.IsEnabled = SidebarList.Items", "RefreshWatchedMarks(force: true);");
        Assert.Contains("if (ClearPlaylistButton.IsEnabled)", fill, StringComparison.Ordinal);
        Assert.Contains("LetUndoBarGo();", fill, StringComparison.Ordinal);
    }

    [Fact]
    public void A_list_made_again_gives_the_keyboard_back_to_its_row()
    {
        var fill = Between(App("MainWindow.xaml.cs"), "private void BindSidebar()", "private string PlaylistHeadingFor(");
        var emptied = fill.IndexOf("SidebarList.Items.Clear();", StringComparison.Ordinal);
        Assert.InRange(fill.IndexOf("var held = KeyboardRow();", StringComparison.Ordinal), 1, emptied);
        Assert.True(fill.IndexOf("GiveKeyboardBack(place, scrolled);", StringComparison.Ordinal) > emptied);
    }

    [Fact]
    public void Alt_with_up_or_down_moves_the_chosen_episode()
    {
        var keys = Between(App("MainWindow.xaml.cs"), "private void Sidebar_KeyDown(", "private void ActivateSidebarItem(");
        Assert.Contains("e.Key == Key.System && e.SystemKey is Key.Up or Key.Down", keys, StringComparison.Ordinal);
        Assert.Contains("_session.MoveEpisode(", keys, StringComparison.Ordinal);
    }

    [Fact]
    public void A_long_name_beside_its_picture_has_two_lines_of_whole_pixels()
    {
        // Every scale Windows offers is a multiple of 25 %, and 16 stays whole at each: a height that is rounded down loses the second line.
        var row = Between(App("MainWindow.xaml.cs"), "private ListBoxItem SidebarRow(", "private static ListBoxItem NamedRow(");
        Assert.Contains("text.LineHeight = 16;", row, StringComparison.Ordinal);
        Assert.Contains("text.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;", row, StringComparison.Ordinal);
        Assert.Contains("text.MaxHeight = 32;", row, StringComparison.Ordinal);
    }

    [Fact]
    public void A_picture_is_loaded_for_a_row_in_view_and_kept_for_the_next_list()
    {
        Assert.Contains("x:Name=\"SidebarList\" AutomationProperties.Name=\"재생목록\" VirtualizingPanel.IsVirtualizing=\"True\" ScrollViewer.CanContentScroll=\"True\"",
            App("MainWindow.xaml"), StringComparison.Ordinal);
        var code = App("MainWindow.PlaylistThumbnails.cs");
        var cell = Between(code, "private FrameworkElement ThumbnailCell(", "private async Task LoadThumbnailAsync(");
        Assert.Contains("_keptThumbnails.TryGetValue(key, out var kept)", cell, StringComparison.Ordinal);
        Assert.InRange(cell.IndexOf("cell.Loaded +=", StringComparison.Ordinal), 1, cell.IndexOf("LoadThumbnailAsync(", StringComparison.Ordinal));
        Assert.Contains("bitmap.Freeze();", code, StringComparison.Ordinal);
    }
}
