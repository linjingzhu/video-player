using System.Text.RegularExpressions;
using VideoPlayer.Core.Playback;
using VideoPlayer.Core.Series;

namespace VideoPlayer.Tests;

// Answers: what does a playlist row and the heading above it say, and is that wired in the window?
// How it looks, and whether the list really scrolls, needs the running app.
public class PlaylistRowTextTests
{
    [Theory]
    [InlineData("Show.S01E03.1080p.mkv", "E03 · Show.S01E03.1080p")]
    [InlineData("S01E03.mkv", "S01E03")]
    [InlineData("여행 2024.mp4", "여행 2024")]
    [InlineData("Vol.1.mkv", "Vol.1")]
    public void A_row_drops_the_extension_and_leads_with_the_episode(string file, string shown)
        => Assert.Equal(shown, PlaylistText.Title(file));

    [Theory]
    [InlineData(0, 100, false, null)]
    [InlineData(0.2, 100, false, 1)]
    [InlineData(42, 100, false, 42)]
    [InlineData(99.9, 100, false, 99)]
    [InlineData(10, 0, false, null)]
    [InlineData(0, 0, true, 100)]
    public void The_watched_mark_says_how_far(double position, double duration, bool completed, int? percent)
    {
        var mark = PlaylistText.Watched(new ResumeEntry
        {
            Key = "k", Path = "p", Size = 1, PositionSeconds = position, DurationSeconds = duration, Completed = completed
        });
        Assert.Equal(percent, mark?.Percent);
        Assert.Equal(completed, mark?.Completed ?? false);
        Assert.Null(PlaylistText.Watched(null));
    }

    [Fact]
    public void The_heading_names_the_show()
    {
        using var workspace = new TempWorkspace();
        var show = Path.Combine(workspace.Root, "작품");
        var season = Path.Combine(show, "S02");
        Directory.CreateDirectory(season);
        File.WriteAllBytes(Path.Combine(season, "a.S02E01.mkv"), [1]);
        var scanned = SeriesScanner.Scan(show);
        Assert.Equal("작품 · S02", PlaylistText.SeasonHeading(scanned, scanned.Seasons[0]));
        Assert.Equal("작품 · S02", PlaylistText.FolderHeading(season));

        var flat = Path.Combine(workspace.Root, "여행 영상");
        Directory.CreateDirectory(flat);
        File.WriteAllBytes(Path.Combine(flat, "a.mkv"), [1]);
        scanned = SeriesScanner.Scan(flat);
        Assert.Equal("여행 영상", PlaylistText.SeasonHeading(scanned, scanned.Seasons[0]));
    }

    [Fact]
    public void Every_saved_position_moves_the_revision()
    {
        using var workspace = new TempWorkspace();
        var engine = new FakeMediaEngine { Duration = 400 };
        var session = new PlaybackSession(engine, workspace.Data);
        session.Open(workspace.File("clip.mp4", [1]));
        var before = session.Resume.Revision;
        engine.Seek(100);
        session.Checkpoint("test");
        Assert.True(session.Resume.Revision > before);
        Assert.Equal(25, PlaylistText.Watched(session.Resume.Find(session.Current!.Value))!.Percent);
    }

    [Fact]
    public void The_window_puts_continue_first_hides_it_for_the_playing_video_and_reveals_the_playing_row()
    {
        var code = RepoSources.Read("src/VideoPlayer.App/MainWindow.xaml.cs");
        Assert.True(code.IndexOf("resume, removable: true", StringComparison.Ordinal) < code.IndexOf("foreach (var episode in folderEpisodes)", StringComparison.Ordinal));
        Assert.Contains("_session.Resume.Continue?.Key == playingNow.Key ? null", code, StringComparison.Ordinal);
        Assert.Contains("RevealPlayingRow(_playingRow", code, StringComparison.Ordinal);
        Assert.Contains("SidebarList.ScrollIntoView(playing)", RepoSources.Read("src/VideoPlayer.App/MainWindow.PlaylistRows.cs"), StringComparison.Ordinal);
    }

    [Fact]
    public void Open_file_has_one_icon_and_the_folder_icon_means_a_folder()
    {
        foreach (var file in new[] { "MainWindow.xaml", "QuickMenuPanel.xaml" })
        {
            var xaml = RepoSources.Read("src/VideoPlayer.App/" + file);
            var buttons = Regex.Matches(xaml, "<Button (?=[^>]*AutomationProperties.Name=\"파일 열기\").*?</Button>", RegexOptions.Singleline);
            Assert.NotEmpty(buttons);
            Assert.All(buttons, button => Assert.Contains("Material.Description", button.Value, StringComparison.Ordinal));
            Assert.All(buttons, button => Assert.DoesNotContain("Material.FolderOpen", button.Value, StringComparison.Ordinal));
        }
    }
}

// Answers: does 실행 취소 put back exactly what was removed, and does it stop when the list it belonged to is gone?
public class PlaylistUndoTests
{
    private static (PlaybackSession Session, TempWorkspace Workspace, string[] Files) ThreeEpisodes()
    {
        var workspace = new TempWorkspace();
        var season = Path.Combine(workspace.Root, "S01");
        Directory.CreateDirectory(season);
        var files = new[] { "S01E01.mkv", "S01E02.mkv", "S01E03.mkv" }.Select(name => Path.Combine(season, name)).ToArray();
        for (var i = 0; i < files.Length; i++)
        {
            File.WriteAllBytes(files[i], [(byte)(i + 1)]);
        }

        var session = new PlaybackSession(new FakeMediaEngine { Duration = 40 }, workspace.Data);
        session.OpenSeriesFolder(workspace.Root);
        return (session, workspace, files);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void A_removed_episode_returns_to_its_place(int index)
    {
        var (session, workspace, files) = ThreeEpisodes();
        using (workspace)
        {
            Assert.False(session.UndoRemoval());
            session.RemoveEpisode(files[index]);
            Assert.True(session.CanUndoRemoval);

            Assert.True(session.UndoRemoval());

            Assert.Equal(files, session.FolderEpisodes.Select(episode => episode.Path));
            Assert.False(session.IsEpisodeRemoved(files[index]));
            Assert.False(session.CanUndoRemoval);
        }
    }

    [Fact]
    public void The_playing_episode_returns_once_also_after_the_next_one_started()
    {
        var (session, workspace, files) = ThreeEpisodes();
        using (workspace)
        {
            session.Open(files[0]);
            session.RemoveEpisode(files[0]);
            session.UndoRemoval();
            Assert.Equal(files, session.FolderEpisodes.Select(episode => episode.Path));

            session.RemoveEpisode(files[0]);
            session.PlayNextEpisode();
            session.UndoRemoval();
            Assert.Equal(files, session.FolderEpisodes.Select(episode => episode.Path));
            Assert.Equal(files[1], session.Current!.Value.Path);
        }
    }

    [Fact]
    public void Undo_keeps_a_dragged_order()
    {
        var (session, workspace, files) = ThreeEpisodes();
        using (workspace)
        {
            session.RemoveEpisode(files[1]);
            Assert.True(session.MoveEpisode(files[2], files[0]));
            session.UndoRemoval();
            Assert.Equal([files[1], files[2], files[0]], session.FolderEpisodes.Select(episode => episode.Path));
            Assert.Equal(session.FolderEpisodes, session.OrderEpisodes(session.FolderEpisodes));
        }
    }

    [Fact]
    public void Clearing_or_opening_another_list_ends_the_offer()
    {
        var (session, workspace, files) = ThreeEpisodes();
        using (workspace)
        using (var elsewhere = new TempWorkspace())
        {
            session.RemoveEpisode(files[0]);
            session.ClearPlaylist();
            Assert.False(session.CanUndoRemoval);

            session.OpenSeriesFolder(workspace.Root);
            session.RemoveEpisode(files[0]);
            session.Open(elsewhere.File("other.mkv", [5]));
            Assert.False(session.CanUndoRemoval);
        }
    }

    [Fact]
    public void A_recent_series_and_a_continue_row_come_back_and_stay_after_a_restart()
    {
        using var workspace = new TempWorkspace();
        var engine = new FakeMediaEngine { Duration = 400 };
        var session = new PlaybackSession(engine, workspace.Data);
        foreach (var name in new[] { "하나", "둘", "셋" })
        {
            var folder = Path.Combine(workspace.Root, name);
            Directory.CreateDirectory(folder);
            session.OpenSeriesFolder(folder);
        }

        var before = session.RecentSeries.Items.ToList();
        session.RemoveRecentSeries(before[1].FolderPath);
        session.UndoRemoval();
        Assert.Equal(before, session.RecentSeries.Items);

        session.Open(workspace.File("clip.mp4", [1]));
        engine.Seek(100);
        session.Checkpoint("test");
        session.RemoveContinueWatching();
        Assert.Null(session.Shell.Sidebar.Resume);
        session.UndoRemoval();
        Assert.NotNull(session.Shell.Sidebar.Resume);

        var restarted = new PlaybackSession(new FakeMediaEngine(), workspace.Data);
        Assert.NotNull(restarted.Shell.Sidebar.Resume);
        Assert.Equal(before.Select(item => item.FolderPath), restarted.RecentSeries.Items.Select(item => item.FolderPath));
    }

    [Fact]
    public void Removing_a_row_shows_the_bar_and_ctrl_z_works_while_the_panel_is_open()
    {
        var code = RepoSources.Read("src/VideoPlayer.App/MainWindow.xaml.cs");
        var remove = code[code.IndexOf("void RemoveSidebarItem(", StringComparison.Ordinal)..code.IndexOf("void ClearPlaylist_Click(", StringComparison.Ordinal)];
        Assert.Contains("ShowUndoBar();", remove, StringComparison.Ordinal);
        Assert.Contains("e.Key == Key.Z\n            && _session.CanUndoRemoval && _session.Shell.Sidebar.Open", code.ReplaceLineEndings("\n"), StringComparison.Ordinal);
        Assert.Contains("Click=\"UndoRemoval_Click\"", RepoSources.Read("src/VideoPlayer.App/MainWindow.xaml"), StringComparison.Ordinal);
    }
}
