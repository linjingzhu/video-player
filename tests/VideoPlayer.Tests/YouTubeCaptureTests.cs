using VideoPlayer.Core.Capture;
using VideoPlayer.Core.Playback;

namespace VideoPlayer.Tests;

// Answers: does continuous capture run on a loaded YouTube video, in seconds, waiting for each picture, and where do its sections stand on
// the seek bar? The engine is a stand-in; real loading times and the look of the marks need the running app.
public class YouTubeCaptureTests
{
    private const string Url = "https://www.youtube.com/watch?v=abcdeFGHI_1";

    private static (PlaybackSession Session, FakeMediaEngine Engine) Open(TempWorkspace workspace)
    {
        var engine = new FakeMediaEngine { Duration = 100 };
        var session = new PlaybackSession(engine, workspace.Data, ytdlpResolver: () => @"C:\Player\yt-dlp.exe");
        Assert.True(session.OpenUrl(Url).Success);
        return (session, engine);
    }

    [Fact]
    public void A_loaded_video_is_captured_in_seconds_under_its_title()
    {
        using var workspace = new TempWorkspace();
        var (session, engine) = Open(workspace);
        Assert.False(session.CanCapture); // still loading
        engine.MediaTitle = "강의 1/2";
        engine.Seek(10);
        engine.SeekPolls = 3;
        Assert.True(session.CanCapture);

        session.OpenCaptureSheet();
        Assert.True(session.Shell.Capture.Open);
        Assert.Equal("1초", session.Shell.Capture.IntervalText);
        session.Shell.Capture.FolderPath = Path.Combine(workspace.Root, "shots");
        session.Shell.Capture.Count = 3;
        session.Shell.Capture.IntervalFrames = 20;

        var result = session.RunStillCapture();
        Assert.Equal(3, result.Saved);
        Assert.Equal(50, engine.Position, 6);
        var names = engine.CapturedPaths.Select(Path.GetFileName).ToArray();
        Assert.All(names, name => Assert.Contains("강의", name));
        Assert.EndsWith("_000010_0001.png", names[0]);
        Assert.EndsWith("_000030_0002.png", names[1]);
        Assert.EndsWith("_000050_0003.png", names[2]);
    }

    [Fact]
    public void The_end_of_the_video_stops_a_run_in_seconds_with_what_was_saved()
    {
        using var workspace = new TempWorkspace();
        var (session, engine) = Open(workspace);
        engine.Seek(70);
        session.OpenCaptureSheet();
        session.Shell.Capture.FolderPath = Path.Combine(workspace.Root, "shots");
        session.Shell.Capture.Count = 5;
        session.Shell.Capture.IntervalFrames = 20;
        var result = session.RunStillCapture();
        Assert.True(result.HitEnd);
        Assert.Equal(2, result.Saved);
    }

    [Fact]
    public async Task A_stream_that_keeps_loading_can_be_stopped()
    {
        using var workspace = new TempWorkspace();
        var (_, engine) = Open(workspace);
        engine.Seek(10);
        engine.SeekPolls = int.MaxValue;
        var asked = 0;
        var result = await StillFrameCapture.RunAsync(
            engine,
            new CaptureJob("v", Path.Combine(workspace.Root, "shots"), 3, 5, CaptureFormat.Png, CaptureIntervalUnit.Seconds, Streaming: true),
            _ => ValueTask.FromResult(++asked < 4));
        Assert.True(result.Cancelled);
        Assert.Equal(1, result.Saved);
    }

    [Fact]
    public void A_picked_unit_stays_and_a_file_starts_in_frames()
    {
        var sheet = new CaptureSheetState();
        Assert.Equal(CaptureIntervalUnit.Frames, sheet.Unit);
        sheet.ChosenUnit = CaptureIntervalUnit.Seconds;
        sheet.DefaultUnit = CaptureIntervalUnit.Frames;
        Assert.Equal("1초", sheet.IntervalText);
    }

    [Fact]
    public void Sections_become_marks_at_their_start_but_not_at_the_edges_or_on_top_of_each_other()
    {
        MediaChapter[] chapters = [new("처음", 0, 25), new("본론", 25, 50), new("", 50, 50.1), new("겹침", 50.1, 100), new("끝", 100, 100)];
        Assert.Equal([99, 199], ChapterMarks.Lefts(chapters, 100, 400, 2));
        Assert.Empty(ChapterMarks.Lefts(chapters, 0, 400, 2));
        Assert.Equal("00:00:30 · 본론", ChapterMarks.Hint(chapters, 30));
        Assert.Equal("00:00:50 · 챕터 3", ChapterMarks.Hint(chapters, 50.05));
        Assert.Equal("00:00:30", ChapterMarks.Hint([], 30)); // a video without sections still has a time under the pointer
    }
}
