using VideoPlayer.Core.Library;
using VideoPlayer.Core.Playback;

namespace VideoPlayer.Tests;

// Answers: is the place the viewer left still known after 정지, whatever comes next? (The engine went back to the start first, and the save on
// closing the window or on opening another video then wrote that start over the place.)
public class StopKeepsThePlaceTests
{
    private const string Closing = "exit";

    private static (PlaybackSession Session, FakeMediaEngine Engine, string Video, TempWorkspace Workspace) StoppedAt(double seconds)
    {
        var workspace = new TempWorkspace();
        var video = workspace.File("film.mkv", [1]);
        var engine = new FakeMediaEngine { Duration = 80 };
        var session = new PlaybackSession(engine, workspace.Data);
        Assert.True(session.Open(video).Success);
        session.SeekAbsolute(seconds);
        session.Stop();
        Assert.Equal(0, engine.Position);
        return (session, engine, video, workspace);
    }

    private static double? Place(PlaybackSession session, string video)
        => session.Resume.Find(video, new FileInfo(video).Length)?.PositionSeconds;

    [Fact]
    public void Closing_the_window_after_a_stop_keeps_the_place()
    {
        var (session, _, video, workspace) = StoppedAt(40);
        using (workspace)
        {
            session.Checkpoint(Closing);
            Assert.Equal(40, Place(session, video));

            var nextDay = new PlaybackSession(new FakeMediaEngine { Duration = 80 }, workspace.Data);
            nextDay.Open(video);
            Assert.Equal(40, nextDay.Engine.Position);
        }
    }

    [Fact]
    public void Another_video_or_an_empty_stage_after_a_stop_keeps_the_place()
    {
        var (session, _, video, workspace) = StoppedAt(40);
        using (workspace)
        {
            session.Open(workspace.File("other.mkv", [2, 2]));
            Assert.Equal(40, Place(session, video));
        }

        var (cleared, _, same, second) = StoppedAt(30);
        using (second)
        {
            cleared.Clear();
            Assert.Equal(30, Place(cleared, same));
        }
    }

    [Fact]
    public void A_second_stop_and_a_way_back_to_the_start_choose_no_new_place()
    {
        var (session, _, video, workspace) = StoppedAt(40);
        using (workspace)
        {
            session.Stop();
            session.SeekAbsolute(0);
            session.SeekRelative(-10);
            session.Checkpoint(Closing);
            Assert.Equal(40, Place(session, video));
        }
    }

    [Fact]
    public void Playing_after_a_stop_begins_at_the_start_and_is_saved_as_always()
    {
        var (session, engine, video, workspace) = StoppedAt(40);
        using (workspace)
        {
            session.PlayPause();
            Assert.False(engine.IsPaused);
            Assert.Equal(0, engine.Position);

            engine.Seek(12);
            session.Checkpoint(Closing);
            Assert.Equal(12, Place(session, video));
        }
    }

    [Fact]
    public void A_place_chosen_after_a_stop_is_saved()
    {
        var (session, _, video, workspace) = StoppedAt(40);
        using (workspace)
        {
            session.SeekAbsolute(20);
            session.Checkpoint(Closing);
            Assert.Equal(20, Place(session, video));
        }

        var (jumped, _, same, second) = StoppedAt(40);
        using (second)
        {
            jumped.SeekRelative(15);
            jumped.Checkpoint(Closing);
            Assert.Equal(15, Place(jumped, same));
        }
    }

    [Fact]
    public void A_video_that_was_over_stays_finished_after_a_stop()
    {
        using var workspace = new TempWorkspace();
        var video = workspace.File("film.mkv", [1]);
        var engine = new FakeMediaEngine { Duration = 80 };
        var session = new PlaybackSession(engine, workspace.Data);
        session.Open(video);
        engine.Seek(80);
        session.Tick(DateTimeOffset.UtcNow);
        session.Stop();
        session.Checkpoint(Closing);
        Assert.True(session.Resume.Find(video, new FileInfo(video).Length)!.Completed);
    }

    [Fact]
    public void The_choice_to_play_the_next_title_by_itself_is_kept()
    {
        using var workspace = new TempWorkspace();
        var session = new PlaybackSession(new FakeMediaEngine(), workspace.Data);
        Assert.True(session.AutoNext);

        session.AutoNext = false;
        Assert.False(new PlaybackSession(new FakeMediaEngine(), workspace.Data).AutoNext);

        session.AutoNext = true;
        Assert.True(new PlaybackSession(new FakeMediaEngine(), workspace.Data).AutoNext);
        Assert.True(AppSettings.FromJson("{}").AutoNext);
    }
}
