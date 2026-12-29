using System.Text.RegularExpressions;
using VideoPlayer.Core.Playback;

namespace VideoPlayer.Tests;

// Answers: what happens to the lists when a folder without videos is opened, and is the series page wired to say what the playlist says?
// The page itself is read as source text; the picture tour opens it and presses keys in it.
public class SeriesPageTests
{
    private static string App(string file) => RepoSources.Read(Path.Combine("src", "VideoPlayer.App", file));

    private static (PlaybackSession Session, TempWorkspace Workspace, string Show, string Empty) ShowAndEmptyFolder()
    {
        var workspace = new TempWorkspace();
        var show = Path.Combine(workspace.Root, "드라마");
        var empty = Path.Combine(workspace.Root, "사진");
        Directory.CreateDirectory(show);
        Directory.CreateDirectory(empty);
        File.WriteAllBytes(Path.Combine(show, "1화.mkv"), [1]);
        File.WriteAllBytes(Path.Combine(show, "2화.mkv"), [1]);
        File.WriteAllBytes(Path.Combine(empty, "사진.jpg"), [1]);
        var session = new PlaybackSession(new FakeMediaEngine { Duration = 40 }, workspace.Data);
        session.OpenSeriesFolder(show);
        return (session, workspace, show, empty);
    }

    [Fact]
    public void A_folder_without_videos_shows_nothing_and_leaves_the_lists_alone()
    {
        var (session, workspace, show, empty) = ShowAndEmptyFolder();
        using (workspace)
        {
            session.RemoveEpisode(Path.Combine(show, "1화.mkv"));
            var recent = session.RecentSeries.Items.ToList();
            var listed = session.FolderEpisodes.ToList();

            Assert.True(session.TryOpenSeriesFolder(empty));

            Assert.Null(session.Series.Season);
            Assert.Empty(session.Series.ListItems(session.Resume, null));
            Assert.Equal(show, Assert.Single(session.Series.Shows).RootPath);
            Assert.Equal(recent, session.RecentSeries.Items);
            Assert.Equal(listed, session.FolderEpisodes);
            Assert.True(session.CanUndoRemoval);
        }
    }

    [Fact]
    public void A_show_whose_videos_are_gone_leaves_the_tree_and_a_good_folder_opens_after_it()
    {
        var (session, workspace, show, empty) = ShowAndEmptyFolder();
        using (workspace)
        {
            foreach (var video in Directory.GetFiles(show))
            {
                File.Delete(video);
            }

            Assert.True(session.TryOpenSeriesFolder(show));
            Assert.Empty(session.Series.Shows);

            File.WriteAllBytes(Path.Combine(empty, "1화.mkv"), [1]);
            Assert.True(session.TryOpenSeriesFolder(empty));
            Assert.Equal("E01", Assert.Single(session.Series.ListItems(session.Resume, null)).Episode);
        }
    }

    [Fact]
    public void Two_seasons_in_one_folder_are_told_apart()
    {
        using var workspace = new TempWorkspace();
        foreach (var name in new[] { "Show.S01E01.mkv", "Show.S01E02.mkv", "Show.S02E01.mkv" })
        {
            workspace.File(name, [1]);
        }

        var session = new PlaybackSession(new FakeMediaEngine { Duration = 40 }, workspace.Data);
        session.OpenSeriesFolder(workspace.Root);

        var rows = session.Series.ListItems(session.Resume, null);
        Assert.Equal(["S01E01", "S01E02", "S02E01"], rows.Select(row => row.Episode));
        Assert.All(rows, row => Assert.Equal("Show", row.Title));
        Assert.Equal("S01–S02 3화", session.Series.FooterLeft());
    }

    [Fact]
    public void An_empty_page_says_what_to_do_instead_of_showing_an_empty_table()
    {
        Assert.Contains("Text=\"재생할 수 있는 영상이 없습니다. 영상이 든 폴더를 바로 열어 주세요.\"", App("SeriesPage.xaml"), StringComparison.Ordinal);
        var code = App("SeriesPage.xaml.cs");
        Assert.Contains("EmptyText.Visibility = items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;", code, StringComparison.Ordinal);
        Assert.Contains("SeriesGrid.Visibility = items.Count == 0 ? Visibility.Collapsed : Visibility.Visible;", code, StringComparison.Ordinal);
    }

    [Fact]
    public void The_playing_episode_has_the_marks_of_the_playlist_and_no_icon_is_a_character()
    {
        var xaml = App("SeriesPage.xaml");
        // Once for the bold text, once for the play mark.
        Assert.Equal(2, Regex.Matches(xaml, "<DataTrigger Binding=\"{Binding Kind}\" Value=\"episode-current\">").Count);
        Assert.Contains("Data=\"{StaticResource Material.PlayArrow}\"", xaml, StringComparison.Ordinal);
        Assert.Contains("Data=\"{StaticResource Material.Check}\"", xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("▶", xaml + App("SeriesPage.xaml.cs") + App("SkinCProgressBrushConverter.cs"), StringComparison.Ordinal);
    }

    [Fact]
    public void The_list_is_one_tab_stop_and_enter_plays_the_row_with_the_keyboard()
    {
        var xaml = App("SeriesPage.xaml");
        Assert.Contains("KeyboardNavigation.TabNavigation=\"Once\"", xaml, StringComparison.Ordinal);
        Assert.Contains("<DataGridCellsPanel KeyboardNavigation.TabNavigation=\"Continue\"/>", xaml, StringComparison.Ordinal);
        var code = App("SeriesPage.xaml.cs");
        var enter = code[code.IndexOf("private void SeriesGrid_KeyDown(", StringComparison.Ordinal)..code.IndexOf("private SeriesSeason? FindSeason(", StringComparison.Ordinal)];
        Assert.Contains("ItemsControl.ContainerFromElement(SeriesGrid, source) is DataGridRow { Item: SeriesListItem item }", enter, StringComparison.Ordinal);
    }

    // Answers: do the row under the mouse and the chosen row show? A row colour set on the grid itself wins over both, and the list looked dead.
    [Fact]
    public void No_row_colour_of_the_grid_hides_the_marks_of_a_row()
    {
        var xaml = App("SeriesPage.xaml");
        Assert.DoesNotContain("RowBackground=", xaml, StringComparison.Ordinal);
        Assert.Contains("<Setter Property=\"Background\" Value=\"{StaticResource SkinASelectionBrush}\"/>", xaml, StringComparison.Ordinal);
    }

    [Fact]
    public void Without_a_folder_there_is_no_empty_tree_beside_the_hint()
        => Assert.Contains("SeriesTree.Visibility = TreeEdge.Visibility = SeriesTree.Items.Count == 0 ? Visibility.Collapsed : Visibility.Visible;", App("SeriesPage.xaml.cs"), StringComparison.Ordinal);

    [Fact]
    public void Lists_rows_and_cells_have_names_for_a_screen_reader()
    {
        var xaml = App("SeriesPage.xaml");
        foreach (var expected in new[]
        {
            "x:Name=\"SeriesTree\" AutomationProperties.Name=\"시즌\"",
            "x:Name=\"SeriesGrid\" AutomationProperties.Name=\"회차 목록\"",
            "Click=\"OpenFolder_Click\" AutomationProperties.Name=\"폴더 열기\"",
            "<Setter Property=\"AutomationProperties.Name\" Value=\"{Binding Progress, Converter={StaticResource SkinCSpokenProgress}}\"/>"
        })
        {
            Assert.Contains(expected, xaml, StringComparison.Ordinal);
        }

        var code = App("SeriesPage.xaml.cs");
        Assert.Contains("AutomationProperties.SetName(showItem, show.Label);", code, StringComparison.Ordinal);
        Assert.Contains("AutomationProperties.SetName(seasonItem, season.Label);", code, StringComparison.Ordinal);
        Assert.Contains("AutomationProperties.SetName(e.Row, PlaylistText.Spoken(item));", code, StringComparison.Ordinal);
    }

    [Fact]
    public void A_name_that_is_cut_ends_in_an_ellipsis_and_shows_whole_on_hover()
    {
        Assert.Contains("<Setter Property=\"TextTrimming\" Value=\"CharacterEllipsis\"/>", App("SeriesPage.xaml"), StringComparison.Ordinal);
        var code = App("SeriesPage.xaml.cs");
        Assert.Contains("TextTrimming = TextTrimming.CharacterEllipsis", code, StringComparison.Ordinal);
        Assert.Contains("ToolTip = node.Path", code, StringComparison.Ordinal);
        Assert.Contains("e.Row.ToolTip = FileNameSanitizer.ForDisplay(", code, StringComparison.Ordinal);
    }
}
