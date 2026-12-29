using VideoPlayer.Core.Playback;

namespace VideoPlayer.Tests;

// Answers: does taking a row out of the playlist panel change only the list (not the files), and does it hold for next/previous
// and for the recent-series history?
public class PlaylistRemoveTests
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

    [Fact]
    public void A_removed_episode_leaves_the_list_but_not_the_disk()
    {
        var (session, workspace, files) = ThreeEpisodes();
        using (workspace)
        {
            Assert.Equal(3, session.FolderEpisodes.Count);

            session.RemoveEpisode(files[1]);

            Assert.True(session.IsEpisodeRemoved(files[1]));
            Assert.DoesNotContain(session.FolderEpisodes, episode => episode.Path == files[1]);
            Assert.Equal(2, session.FolderEpisodes.Count);
            Assert.True(File.Exists(files[1]));
        }
    }

    [Fact]
    public void Opening_the_folder_again_brings_the_removed_episode_back()
    {
        var (session, workspace, files) = ThreeEpisodes();
        using (workspace)
        {
            session.RemoveEpisode(files[0]);
            Assert.Equal(2, session.FolderEpisodes.Count);

            session.OpenSeriesFolder(workspace.Root);

            Assert.False(session.IsEpisodeRemoved(files[0]));
            Assert.Equal(3, session.FolderEpisodes.Count);
        }
    }

    [Fact]
    public void Removing_the_playing_video_keeps_it_playing_and_opening_it_again_brings_only_it_back()
    {
        var (session, workspace, files) = ThreeEpisodes();
        using (workspace)
        {
            session.Open(files[0]);
            session.RemoveEpisode(files[0]);
            session.RemoveEpisode(files[2]);

            Assert.Equal(files[0], session.Current!.Value.Path);
            Assert.False(session.Engine.IsPaused);
            Assert.Equal([files[1]], session.FolderEpisodes.Where(e => !session.IsEpisodeRemoved(e.Path)).Select(e => e.Path));

            session.Open(files[0]);

            Assert.False(session.IsEpisodeRemoved(files[0]));
            Assert.Equal([files[0], files[1]], session.FolderEpisodes.Select(episode => episode.Path));
        }
    }

    [Fact]
    public void Next_goes_on_from_a_removed_playing_episode_and_previous_does_not_return_to_it()
    {
        var (session, workspace, files) = ThreeEpisodes();
        using (workspace)
        {
            session.Open(files[1]);
            session.RemoveEpisode(files[1]);

            session.PlayNextEpisode();
            Assert.Equal(files[2], session.Current!.Value.Path);

            session.PlayPreviousEpisode();
            Assert.Equal(files[0], session.Current!.Value.Path);
        }
    }

    [Fact]
    public void Reopening_a_removed_episode_keeps_the_next_season_and_the_dragged_order()
    {
        var (session, workspace, files) = ThreeEpisodes();
        using (workspace)
        {
            var second = Path.Combine(workspace.Root, "S02");
            Directory.CreateDirectory(second);
            var later = Path.Combine(second, "S02E01.mkv");
            File.WriteAllBytes(later, [9]);
            session.OpenSeriesFolder(workspace.Root);
            Assert.True(session.MoveEpisode(files[2], files[0]));
            session.RemoveEpisode(files[0]);

            session.Open(files[0]);

            var paths = session.FolderEpisodes.Select(episode => episode.Path).ToList();
            Assert.Contains(later, paths);
            Assert.True(paths.IndexOf(files[2]) < paths.IndexOf(files[1]));
        }
    }

    [Fact]
    public void A_removed_continue_row_stays_away_while_the_video_plays_and_keeps_the_position()
    {
        using var workspace = new TempWorkspace();
        var video = workspace.File("clip.mp4", [1]);
        var engine = new FakeMediaEngine { Duration = 400 };
        var session = new PlaybackSession(engine, workspace.Data);
        session.Open(video);
        engine.Seek(100);
        session.Checkpoint("test");
        Assert.NotNull(session.Shell.Sidebar.Resume);

        session.RemoveContinueWatching();
        engine.Seek(120);
        session.Checkpoint("test");

        Assert.Null(session.Shell.Sidebar.Resume);
        var restarted = new PlaybackSession(new FakeMediaEngine { Duration = 400 }, workspace.Data);
        Assert.Null(restarted.Shell.Sidebar.Resume);

        session.Open(video);
        Assert.Equal(120, engine.Position);
        session.Checkpoint("test");
        Assert.NotNull(session.Shell.Sidebar.Resume);
    }

    [Fact]
    public void Clearing_empties_everything_but_not_the_files_the_position_or_the_playback()
    {
        var (session, workspace, files) = ThreeEpisodes();
        using (workspace)
        {
            session.Open(files[0]);
            session.Engine.Seek(15);

            session.ClearPlaylist();
            session.Checkpoint("test");

            Assert.All(files, file => Assert.True(session.IsEpisodeRemoved(file) && File.Exists(file)));
            Assert.Empty(session.Shell.Sidebar.RecentSeries);
            Assert.Null(session.Shell.Sidebar.Resume);
            Assert.False(session.Engine.IsPaused);
            var restarted = new PlaybackSession(new FakeMediaEngine { Duration = 40 }, workspace.Data);
            Assert.Empty(restarted.RecentSeries.Items);
            Assert.Null(restarted.Shell.Sidebar.Resume);
            Assert.True(restarted.Resume.PositionOrZero(session.Current!.Value) > 0);

            // The next file starts a fresh list with its neighbours, so next and auto-next work again.
            session.Open(files[1]);
            Assert.Equal(files, session.FolderEpisodes.Select(episode => episode.Path));
            Assert.All(files, file => Assert.False(session.IsEpisodeRemoved(file)));
        }
    }

    [Fact]
    public void A_cleared_list_stays_empty_when_another_folder_or_a_broken_file_is_opened()
    {
        var (session, workspace, files) = ThreeEpisodes();
        using (workspace)
        using (var elsewhere = new TempWorkspace())
        {
            session.Open(files[0]);
            session.ClearPlaylist();

            ((FakeMediaEngine)session.Engine).FailOpen = true;
            Assert.False(session.Open(files[1]).Success);
            Assert.All(files, file => Assert.True(session.IsEpisodeRemoved(file)));
            ((FakeMediaEngine)session.Engine).FailOpen = false;

            var season = Path.Combine(elsewhere.Root, "S01");
            Directory.CreateDirectory(season);
            var others = new[] { "Other.S01E01.mkv", "Other.S01E02.mkv" }.Select(name => Path.Combine(season, name)).ToArray();
            foreach (var other in others)
            {
                File.WriteAllBytes(other, [7]);
            }

            session.OpenSeriesFolder(elsewhere.Root);
            Assert.All(files, file => Assert.True(session.IsEpisodeRemoved(file)));
            Assert.Equal(others, session.FolderEpisodes.Select(episode => episode.Path));

            session.Open(others[0]);
            Assert.Equal(others, session.FolderEpisodes.Select(episode => episode.Path));
        }
    }

    [Fact]
    public void What_is_removed_and_moved_in_a_folder_opened_after_a_clearing_stays_so_when_an_episode_is_played()
    {
        var (session, workspace, files) = ThreeEpisodes();
        using (workspace)
        using (var elsewhere = new TempWorkspace())
        {
            string[] films = [elsewhere.File("영화.mp4", [7]), elsewhere.File("예고편.mp4", [7])];
            session.Open(films[0]);
            session.ClearPlaylist();
            session.OpenSeriesFolder(workspace.Root);
            session.RemoveEpisode(files[0]);
            Assert.True(session.MoveEpisode(files[2], files[1]));
            Assert.All(films, film => Assert.True(session.IsEpisodeRemoved(film)));

            session.Open(files[1]);

            Assert.Equal([files[2], files[1]], session.FolderEpisodes.Select(episode => episode.Path));
            Assert.True(session.UndoRemoval());
            Assert.Equal([files[2], files[0], files[1]], session.FolderEpisodes.Select(episode => episode.Path));

            // What was cleared is whole again once one of it is opened.
            session.Open(films[0]);
            Assert.Equal(films, session.FolderEpisodes.Select(episode => episode.Path));
        }
    }

    [Fact]
    public void Clearing_during_the_countdown_stops_the_automatic_next()
    {
        var (session, workspace, files) = ThreeEpisodes();
        using (workspace)
        {
            session.Open(files[0]);
            session.Engine.Seek(40);
            var now = DateTimeOffset.UtcNow;
            session.Tick(now);
            Assert.True(session.AutoNextOffer.Pending);

            session.ClearPlaylist();
            session.Tick(now.AddSeconds(5));

            Assert.Equal(files[0], session.Current!.Value.Path);
        }
    }

    [Fact]
    public void The_clear_button_sits_left_of_the_view_toggle_and_offers_an_undo_instead_of_a_question()
    {
        var xaml = RepoSources.Read("src/VideoPlayer.App/MainWindow.xaml");
        var clear = xaml.IndexOf("x:Name=\"ClearPlaylistButton\"", StringComparison.Ordinal);
        Assert.True(clear > 0 && clear < xaml.IndexOf("x:Name=\"PlaylistViewToggle\"", StringComparison.Ordinal));
        var code = RepoSources.Read("src/VideoPlayer.App/MainWindow.xaml.cs");
        code = code[code.IndexOf("void ClearPlaylist_Click(", StringComparison.Ordinal)..];
        code = code[..code.IndexOf("\n    }", StringComparison.Ordinal)];
        Assert.DoesNotContain("MessageBox", code, StringComparison.Ordinal);
        var cleared = code.IndexOf("_session.ClearPlaylist();", StringComparison.Ordinal);
        Assert.True(cleared > 0 && cleared < code.IndexOf("ShowUndoBar(PlaylistText.ClearedNotice, stays: true);", StringComparison.Ordinal));
    }

    [Fact]
    public void Every_media_row_has_the_button_and_a_selected_row_shows_it()
    {
        var code = RepoSources.Read("src/VideoPlayer.App/MainWindow.xaml.cs");
        Assert.Contains("SidebarRow(currentLabel!, source, removable: true", code, StringComparison.Ordinal);
        Assert.Contains("resume, removable: true", code, StringComparison.Ordinal);
        var style = RepoSources.Read("src/VideoPlayer.App/App.xaml");
        style = style[style.IndexOf("x:Key=\"PlaylistRemoveButton\"", StringComparison.Ordinal)..];
        style = style[..style.IndexOf("</Style>", StringComparison.Ordinal)];
        Assert.Contains("{Binding IsMouseOver, RelativeSource={RelativeSource AncestorType=ListBoxItem}}", style, StringComparison.Ordinal);
        Assert.Contains("{Binding IsSelected, RelativeSource={RelativeSource AncestorType=ListBoxItem}}", style, StringComparison.Ordinal);
    }

    [Fact]
    public void A_removed_recent_series_leaves_the_history_and_stays_gone_after_a_restart()
    {
        var (session, workspace, _) = ThreeEpisodes();
        using (workspace)
        {
            var folder = Assert.Single(session.RecentSeries.Items).FolderPath;

            session.RemoveRecentSeries(folder);

            Assert.Empty(session.RecentSeries.Items);
            Assert.Empty(session.Shell.Sidebar.RecentSeries);
            var reopened = new PlaybackSession(new FakeMediaEngine(), workspace.Data);
            Assert.Empty(reopened.RecentSeries.Items);
        }
    }
}
