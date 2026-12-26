using VideoPlayer.Core.Media;
using VideoPlayer.Core.Playback;
using VideoPlayer.Core.Shell;

namespace VideoPlayer.Tests;

/// <summary>Session rules for the end of a video and the saved place. The same cases with real libmpv are in VideoPlayer.Smoke.</summary>
public class PlaybackEndAndResumeTests
{
    private const string Url = "https://example.com/video.mp4";

    [Theory]
    [InlineData("wmv1")]
    [InlineData("wmv2")]
    [InlineData("wmv3")]
    [InlineData("vc1")]
    [InlineData("msmpeg4v3")]
    [InlineData("mpeg2video")]
    [InlineData("mjpeg")]
    [InlineData("h263")]
    public void Codecs_inside_wmv_and_old_avi_files_open(string codec)
    {
        using var workspace = new TempWorkspace();
        var session = new PlaybackSession(new FakeMediaEngine { VideoCodec = codec, AudioCodec = "wmav2" }, workspace.Data);
        Assert.True(session.Open(workspace.File("old.wmv", [1])).Success);
        Assert.False(SupportedFormats.IsSupportedVideoCodec("prores"));
    }

    [Fact]
    public void A_file_cut_off_before_its_length_still_ends_and_counts_as_watched()
    {
        using var workspace = new TempWorkspace();
        var engine = new FakeMediaEngine { Duration = 1000 };
        var session = new PlaybackSession(engine, workspace.Data);
        session.Open(workspace.File("cut.mp4", [1]));
        engine.Seek(400);
        engine.CutOff = true;
        session.Tick(DateTimeOffset.UtcNow);

        Assert.True(session.Shell.IsPaused);
        Assert.Equal(UiCopy.PlaybackEnded, session.Shell.ClipBanner.Text);
        Assert.Equal(0, session.Resume.PositionOrZero(session.Current!.Value));
    }

    [Fact]
    public void Repeat_restarts_a_file_and_a_range_that_stop_early()
    {
        using var workspace = new TempWorkspace();
        var engine = new FakeMediaEngine { Duration = 1000 };
        var session = new PlaybackSession(engine, workspace.Data);
        session.Open(workspace.File("cut.mp4", [1]));
        session.TogglePlaybackLoop();
        engine.Seek(400);
        engine.CutOff = true;
        session.Tick(DateTimeOffset.UtcNow);
        Assert.Equal(0, engine.Position);
        Assert.False(engine.IsPaused);

        session.TogglePlaybackLoop();
        engine.CutOff = false;
        engine.Seek(100);
        session.SetInMark();
        engine.Seek(500);
        session.SetOutMark();
        session.TogglePlaybackLoop();
        engine.Seek(400);
        engine.CutOff = true;
        session.Tick(DateTimeOffset.UtcNow);
        Assert.Equal(100, engine.Position);
    }

    [Fact]
    public void An_address_whose_connection_breaks_keeps_its_place_and_play_tries_again_there()
    {
        using var workspace = new TempWorkspace();
        var engine = new FakeMediaEngine { Duration = 1000 };
        var session = new PlaybackSession(engine, workspace.Data);
        session.OpenUrl(Url);
        engine.Seek(400);
        engine.CutOff = true;
        session.Tick(DateTimeOffset.UtcNow);

        Assert.Equal(UiCopy.StreamCutOff, session.Shell.ClipBanner.Text);
        Assert.False(session.AutoNextOffer.Pending);
        Assert.Equal(400, session.Resume.PositionOrZero(MediaIdentity.FromUrl(Url)));

        session.PlayPause();
        Assert.Equal(400, engine.Position);
        Assert.False(engine.IsPaused);
    }

    [Fact]
    public void Leaving_while_an_address_loads_keeps_the_saved_place()
    {
        using var workspace = new TempWorkspace();
        var session = new PlaybackSession(new FakeMediaEngine { Duration = 0 }, workspace.Data);
        var identity = MediaIdentity.FromUrl(Url);
        session.OpenUrl(Url);
        session.Resume.Apply(CompletionPolicy.SaveCurrentPosition(identity, 1234, 3600));
        session.Checkpoint("exit");
        Assert.Equal(1234, session.Resume.PositionOrZero(identity));
        session.Clear();
        Assert.Equal(1234, session.Resume.PositionOrZero(identity));
    }

    [Fact]
    public void A_file_that_does_not_open_does_not_leave_the_video_before_it_as_the_current_one()
    {
        using var workspace = new TempWorkspace();
        var engine = new FakeMediaEngine();
        var session = new PlaybackSession(engine, workspace.Data);
        session.Open(workspace.File("good.mkv", [1]));
        engine.FailOpen = true;
        Assert.False(session.Open(workspace.File("bad.mkv", [2])).Success);
        Assert.Null(session.Current);
    }

    [Fact]
    public void Mpv_gets_an_argument_list_and_its_own_surface_count()
    {
        var native = RepoSources.Read(Path.Combine("src", "VideoPlayer.App", "Playback", "MpvNative.cs"));
        Assert.DoesNotContain("mpv_command_string", native, StringComparison.Ordinal);
        var engine = RepoSources.Read(Path.Combine("src", "VideoPlayer.App", "Playback", "MpvMediaEngine.cs"));
        Assert.DoesNotContain("hwdec-extra-frames", engine, StringComparison.Ordinal);
    }
}
