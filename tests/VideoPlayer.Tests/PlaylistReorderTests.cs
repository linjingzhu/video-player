using VideoPlayer.Core.Playback;

namespace VideoPlayer.Tests;

// Answers: does dragging an episode to a new place change the list order, and does the order that next/previous walk follow it?
public class PlaylistReorderTests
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

    private static string[] Names(PlaybackSession session) => session.FolderEpisodes.Select(e => Path.GetFileName(e.Path)).ToArray();

    [Fact]
    public void Moving_an_episode_before_another_changes_the_order()
    {
        var (session, workspace, files) = ThreeEpisodes();
        using (workspace)
        {
            Assert.Equal(["S01E01.mkv", "S01E02.mkv", "S01E03.mkv"], Names(session));

            Assert.True(session.MoveEpisode(files[2], files[0]));

            Assert.Equal(["S01E03.mkv", "S01E01.mkv", "S01E02.mkv"], Names(session));
        }
    }

    [Fact]
    public void A_null_target_moves_the_episode_to_the_end()
    {
        var (session, workspace, files) = ThreeEpisodes();
        using (workspace)
        {
            Assert.True(session.MoveEpisode(files[0], null));

            Assert.Equal(["S01E02.mkv", "S01E03.mkv", "S01E01.mkv"], Names(session));
        }
    }

    [Fact]
    public void Dropping_where_the_row_already_is_changes_nothing()
    {
        var (session, workspace, files) = ThreeEpisodes();
        using (workspace)
        {
            Assert.False(session.MoveEpisode(files[1], files[2]));
            Assert.False(session.MoveEpisode(files[1], files[1]));
            Assert.False(session.MoveEpisode(files[2], null));

            Assert.Equal(["S01E01.mkv", "S01E02.mkv", "S01E03.mkv"], Names(session));
        }
    }

    [Fact]
    public void The_order_is_what_the_panel_shows_and_what_a_removal_keeps()
    {
        var (session, workspace, files) = ThreeEpisodes();
        using (workspace)
        {
            session.MoveEpisode(files[2], files[0]);
            var scanOrder = session.Series.Shows.SelectMany(s => s.Seasons).SelectMany(s => s.Episodes).ToList();

            Assert.Equal(["S01E03.mkv", "S01E01.mkv", "S01E02.mkv"], session.OrderEpisodes(scanOrder).Select(e => Path.GetFileName(e.Path)));

            session.RemoveEpisode(files[0]);
            Assert.Equal(["S01E03.mkv", "S01E02.mkv"], Names(session));
        }
    }

    [Fact]
    public void Opening_the_folder_again_restores_the_scan_order()
    {
        var (session, workspace, files) = ThreeEpisodes();
        using (workspace)
        {
            session.MoveEpisode(files[2], files[0]);

            session.OpenSeriesFolder(workspace.Root);

            Assert.Equal(["S01E01.mkv", "S01E02.mkv", "S01E03.mkv"], Names(session));
        }
    }
}
