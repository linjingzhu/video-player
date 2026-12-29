using System.Text.RegularExpressions;
using VideoPlayer.Core.Playback;
using VideoPlayer.Core.Series;
using VideoPlayer.Core.Shell;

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
    [InlineData("봄날의 기록 S01E01 첫 만남.mkv", "E01 · 첫 만남")]
    [InlineData("S01E02 두 번째 이야기.mkv", "E02 · 두 번째 이야기")]
    [InlineData("쇼 - S01E03 - 제목.mkv", "E03 · 제목")]
    [InlineData("쇼 [E03] 제목.mkv", "E03 · 제목")]
    [InlineData("무한도전 제3회 제목.mkv", "E03 · 제목")]
    [InlineData("Show.S01E03.The.Long.Night.1080p.WEB-DL.x264.mkv", "E03 · The.Long.Night.1080p.WEB-DL.x264")]
    public void A_row_among_episodes_shows_what_follows_the_code(string file, string shown)
        => Assert.Equal(shown, PlaylistText.EpisodeRow(file));

    [Theory]
    [InlineData("무한도전 12화.mkv", "E12 · 무한도전")]
    [InlineData("응답하라 1988 3화.mkv", "E03 · 응답하라 1988")]
    [InlineData("Show.S01E03.1080p.mkv", "E03 · Show")]
    [InlineData("사랑의 불시착.E01.191214.720p-NEXT.mkv", "E01 · 사랑의 불시착")]
    public void With_nothing_but_the_recording_after_the_code_the_name_before_it_stays(string file, string shown)
        => Assert.Equal(shown, PlaylistText.EpisodeRow(file));

    // Only a code, no code at all, a number that belongs to a word, and a number the title itself may begin with.
    [Theory]
    [InlineData("S01E03")]
    [InlineData("여행 2024")]
    [InlineData("야구 9회말 끝내기")]
    [InlineData("제3회 영화제")]
    [InlineData("E3 2019 발표")]
    public void A_name_that_would_lose_something_is_shown_whole(string name)
    {
        Assert.Equal(name, PlaylistText.EpisodeRow(name + ".mkv"));
        Assert.Equal(name, PlaylistText.EpisodeName(name + ".mkv"));
    }

    [Fact]
    public void Rows_of_several_shows_in_one_folder_keep_the_names_of_the_shows()
    {
        string[] files = ["쇼A S01E01 하나.mkv", "쇼B S01E01 하나.mkv"];
        var names = PlaylistText.NamesOf(files);
        Assert.Equal(["E01 · 쇼A S01E01 하나", "E01 · 쇼B S01E01 하나"], files.Select(file => PlaylistText.EpisodeRow(file, names)));
        Assert.Equal(["쇼A S01E01 하나", "쇼B S01E01 하나"], files.Select(file => PlaylistText.EpisodeName(file, names)));

        // One show, written in two ways, with a name that has only the code and an opening beside it.
        Assert.Equal(new RowNames(Whole: false, Seasons: false), PlaylistText.NamesOf(["My.Show.S01E01.mkv", "my show - S01E02.mkv", "S01E03.mkv", "opening.mkv"]));
    }

    // Two seasons, two seasons with names of their own beside a file without a number, one episode in two versions.
    [Theory]
    [InlineData("Show.S01E01.mkv|Show.S01E02.mkv|Show.S02E01.mkv", "S01E01 · Show|S01E02 · Show|S02E01 · Show")]
    [InlineData("쇼 S01E01 첫 만남.mkv|쇼 S02E01 재회.mkv|예고편.mkv", "S01E01 · 첫 만남|S02E01 · 재회|예고편")]
    [InlineData("Show.S01E01.1080p.mkv|Show.S01E01.720p.mkv", "E01 · Show.S01E01.1080p|E01 · Show.S01E01.720p")]
    public void No_two_rows_of_a_list_read_the_same(string files, string shown)
    {
        var names = PlaylistText.NamesOf(files.Split('|'));
        Assert.Equal(shown.Split('|'), files.Split('|').Select(file => PlaylistText.EpisodeRow(file, names)));
    }

    [Fact]
    public void A_screen_reader_hears_words_and_not_signs()
    {
        var item = new SeriesListItem("E02", "두 번째 이야기", "58%", "S01E02 두 번째 이야기.mkv", 1, "episode");
        Assert.Equal("E02 · 두 번째 이야기", PlaylistText.Spoken(item));
        Assert.Equal("재생 중 · E02 · 두 번째 이야기", PlaylistText.Spoken(item with { Kind = "episode-current" }));
        Assert.Equal("여행 2024", PlaylistText.Spoken(item with { Episode = "-", Title = "여행 2024" }));
        Assert.Equal("E02 두 번째 이야기", item.ToString());

        Assert.Equal("다 봄", PlaylistText.SpokenProgress("✓"));
        Assert.Equal("58% 봄", PlaylistText.SpokenProgress("58%"));
        Assert.Equal("안 봄", PlaylistText.SpokenProgress("-"));
    }

    [Theory]
    [InlineData(0, 100, false, null)]
    [InlineData(0.2, 100, false, 1)]
    [InlineData(42, 100, false, 42)]
    [InlineData(58, 100, false, 58)]
    [InlineData(57.6, 100, false, 58)]
    [InlineData(57.4, 100, false, 57)]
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
    public void Opening_another_list_ends_the_offer()
    {
        var (session, workspace, files) = ThreeEpisodes();
        using (workspace)
        using (var elsewhere = new TempWorkspace())
        {
            session.RemoveEpisode(files[0]);
            session.Open(elsewhere.File("other.mkv", [5]));
            Assert.False(session.CanUndoRemoval);

            session.OpenSeriesFolder(workspace.Root);
            session.ClearPlaylist();
            Assert.True(session.CanUndoRemoval);
            session.Open(elsewhere.File("another.mkv", [5]));
            Assert.False(session.CanUndoRemoval);
        }
    }

    [Fact]
    public void A_cleared_list_comes_back_whole()
    {
        var (session, workspace, files) = ThreeEpisodes();
        using (workspace)
        {
            // A list with a history: one row is gone, the others were dragged, and one of them is half watched and playing.
            session.RemoveEpisode(files[1]);
            Assert.True(session.MoveEpisode(files[2], files[0]));
            session.Open(files[2]);
            session.SeekAbsolute(20);
            session.Checkpoint("test");
            var recent = session.RecentSeries.Items.ToList();
            Assert.Single(recent);

            session.ClearPlaylist();
            Assert.All(session.FolderEpisodes, episode => Assert.True(session.IsEpisodeRemoved(episode.Path)));
            Assert.Empty(session.RecentSeries.Items);
            Assert.Null(session.Shell.Sidebar.Resume);

            Assert.True(session.UndoRemoval());

            Assert.Equal([files[2], files[0]], session.FolderEpisodes.Select(episode => episode.Path));
            Assert.Equal(session.FolderEpisodes, session.OrderEpisodes(session.FolderEpisodes));
            Assert.Equal([files[1]], files.Where(session.IsEpisodeRemoved));
            Assert.Equal(recent, session.RecentSeries.Items);
            Assert.Equal(files[2], session.Shell.Sidebar.Resume!.Path);
            Assert.False(session.CanUndoRemoval);

            // As before the clearing: the playing video keeps its 이어보기, next follows the dragged order, and a restart finds it all.
            session.SeekAbsolute(25);
            session.Checkpoint("test");
            var restarted = new PlaybackSession(new FakeMediaEngine { Duration = 40 }, workspace.Data);
            Assert.Equal(25, restarted.Resume.Continue!.PositionSeconds);
            Assert.Equal(recent.Select(item => item.FolderPath), restarted.RecentSeries.Items.Select(item => item.FolderPath));
            session.PlayNextEpisode();
            Assert.Equal(files[0], session.Current!.Value.Path);
        }
    }

    [Fact]
    public void A_video_that_does_not_open_leaves_the_cleared_list_to_be_put_back()
    {
        var (session, workspace, files) = ThreeEpisodes();
        using (workspace)
        {
            session.Open(files[0]);
            session.ClearPlaylist();
            ((FakeMediaEngine)session.Engine).FailOpen = true;
            Assert.False(session.Open(files[1]).Success);
            ((FakeMediaEngine)session.Engine).FailOpen = false;

            Assert.True(session.UndoRemoval());

            Assert.Equal(files, session.FolderEpisodes.Select(episode => episode.Path));
            Assert.DoesNotContain(files, session.IsEpisodeRemoved);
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
            File.WriteAllBytes(Path.Combine(folder, "1화.mkv"), [1]);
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
