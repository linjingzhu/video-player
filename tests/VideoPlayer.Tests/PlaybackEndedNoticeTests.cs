using VideoPlayer.Core.Playback;
using VideoPlayer.Core.Shell;

namespace VideoPlayer.Tests;

// Answers: when a video with nothing after it reaches its end, does the screen say so? (A person who watched a clip to the
// last frame saw the picture stop with no word.) The banner is drawn in the overlay window; whether it can be read on a
// real screen is for a person (or a real-screen capture) to check.
public class PlaybackEndedNoticeTests
{
    [Fact]
    public void A_single_video_that_reaches_its_end_says_it_ended()
    {
        using var workspace = new TempWorkspace();
        var video = workspace.File("show.mkv", [1]);
        var engine = new FakeMediaEngine { Duration = 80 };
        var session = new PlaybackSession(engine, workspace.Data);
        session.Open(video);

        session.SeekAbsolute(79.9);
        session.Tick(DateTimeOffset.UtcNow);

        Assert.True(session.Shell.ClipBanner.Visible);
        Assert.Equal(UiCopy.PlaybackEnded, session.Shell.ClipBanner.Text);
        Assert.True(session.Shell.IsPaused);
    }

    [Fact]
    public void An_episode_that_offers_a_next_one_says_nothing_because_the_offer_is_the_message()
    {
        using var workspace = new TempWorkspace();
        var season = Path.Combine(workspace.Root, "S01");
        Directory.CreateDirectory(season);
        var first = Path.Combine(season, "S01E01.mkv");
        File.WriteAllBytes(first, [1]);
        File.WriteAllBytes(Path.Combine(season, "S01E02.mkv"), [2]);
        var engine = new FakeMediaEngine { Duration = 40 };
        var session = new PlaybackSession(engine, workspace.Data);
        session.OpenSeriesFolder(workspace.Root);
        Assert.True(session.Open(first).Success);

        engine.Seek(40);
        session.Tick(DateTimeOffset.UtcNow);

        Assert.True(session.AutoNextOffer.Pending);
        Assert.False(session.Shell.ClipBanner.Visible);
    }

    [Fact]
    public void With_repeat_on_the_end_is_not_an_end_and_says_nothing()
    {
        using var workspace = new TempWorkspace();
        var engine = new FakeMediaEngine { Duration = 80 };
        var session = new PlaybackSession(engine, workspace.Data);
        session.Open(workspace.File("show.mkv", [1]));
        session.TogglePlaybackLoop();
        Assert.Equal(UiCopy.LoopFileOn, session.Shell.ClipBanner.Text);
        session.Shell.ClipBanner.Clear();

        engine.Seek(79.9);
        session.Tick(DateTimeOffset.UtcNow);

        Assert.False(session.Shell.ClipBanner.Visible);
    }

    [Fact]
    public void Playing_again_after_the_end_and_reaching_it_again_says_so_again()
    {
        using var workspace = new TempWorkspace();
        var engine = new FakeMediaEngine { Duration = 80 };
        var session = new PlaybackSession(engine, workspace.Data);
        session.Open(workspace.File("show.mkv", [1]));

        engine.Seek(79.9);
        session.Tick(DateTimeOffset.UtcNow);
        Assert.Equal(UiCopy.PlaybackEnded, session.Shell.ClipBanner.Text);

        session.Shell.ClipBanner.Clear();
        session.PlayPause();
        Assert.False(session.Shell.IsPaused);
        Assert.False(session.Shell.ClipBanner.Visible);

        engine.Seek(79.9);
        session.Tick(DateTimeOffset.UtcNow);

        Assert.Equal(UiCopy.PlaybackEnded, session.Shell.ClipBanner.Text);
    }

    [Fact]
    public void Nothing_is_said_while_the_video_is_still_playing()
    {
        using var workspace = new TempWorkspace();
        var video = workspace.File("show.mkv", [1]);
        var engine = new FakeMediaEngine { Duration = 80 };
        var session = new PlaybackSession(engine, workspace.Data);
        session.Open(video);

        session.SeekAbsolute(40);
        session.Tick(DateTimeOffset.UtcNow);

        Assert.False(session.Shell.ClipBanner.Visible);
    }
}
