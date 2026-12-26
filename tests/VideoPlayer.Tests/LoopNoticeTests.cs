using VideoPlayer.Core.Playback;
using VideoPlayer.Core.Shell;

namespace VideoPlayer.Tests;

// Answers: does switching repeat on or off say so? (P4, e4 D-2: loop-on showed only as a menu check and a faint band, and the
// floating controller had no 시작/끝/반복 buttons then, so nothing on the picture told the person the switch had taken.)
public class LoopNoticeTests
{
    private static (PlaybackSession Session, FakeMediaEngine Engine, TempWorkspace Workspace) Open()
    {
        var workspace = new TempWorkspace();
        var engine = new FakeMediaEngine { Duration = 100 };
        var session = new PlaybackSession(engine, workspace.Data);
        session.Open(workspace.File("episode.mkv", [1]));
        return (session, engine, workspace);
    }

    [Fact]
    public void L_on_a_whole_file_says_file_repeat_on_and_then_off()
    {
        var (session, _, workspace) = Open();
        using var _w = workspace;

        session.TogglePlaybackLoop();
        Assert.Equal(UiCopy.LoopFileOn, session.Shell.ClipBanner.Text);

        session.TogglePlaybackLoop();
        Assert.Equal(UiCopy.LoopOff, session.Shell.ClipBanner.Text);
    }

    [Fact]
    public void L_with_both_marks_says_range_repeat_on_and_the_menu_row_says_it_too()
    {
        var (session, engine, workspace) = Open();
        using var _w = workspace;
        engine.Seek(12);
        session.SetInMark();
        engine.Seek(48);
        session.SetOutMark();
        session.Shell.ClipBanner.Clear();

        session.TogglePlaybackLoop();
        Assert.True(session.LoopEnabled);
        Assert.Equal(UiCopy.LoopRangeOn, session.Shell.ClipBanner.Text);

        session.Shell.ClipBanner.Clear();
        Assert.True(session.ToggleLoopRange());
        Assert.False(session.LoopEnabled);
        Assert.Equal(UiCopy.LoopOff, session.Shell.ClipBanner.Text);

        Assert.True(session.ToggleLoopRange());
        Assert.Equal(UiCopy.LoopRangeOn, session.Shell.ClipBanner.Text);
    }
}
