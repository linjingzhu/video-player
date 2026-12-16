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
