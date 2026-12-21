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
