using VideoPlayer.Core.Capture;
using VideoPlayer.Core.Playback;
using VideoPlayer.Core.Shell;

namespace VideoPlayer.Tests;

public sealed class SnapshotTests : IDisposable
{
    private static readonly DateTime Now = new(2026, 12, 22, 9, 5, 7);
    private readonly string _root = Path.Combine(Path.GetTempPath(), "ieseo-snap-" + Guid.NewGuid().ToString("N"));

    public SnapshotTests() => Directory.CreateDirectory(_root);

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void The_name_is_the_video_name_and_the_local_time()
        => Assert.Equal("영상 01-2026-12-22-09-05-07.jpg", Snapshot.FileName("영상 01", Now));

    [Fact]
    public void A_long_or_unsafe_title_still_gives_a_usable_name()
    {
        Assert.Equal("a_b_c-2026-12-22-09-05-07.jpg", Snapshot.FileName("a/b:c", Now));
        var name = Snapshot.FileName(new string('가', 119) + "😀😀", Now);
        Assert.Equal(new string('가', 119) + "-2026-12-22-09-05-07.jpg", name);
    }

    [Fact]
    public void A_file_video_is_saved_without_pausing_and_never_over_an_older_picture()
    {
        var (session, engine) = Open();
        var folder = Path.Combine(_root, Snapshot.FolderName);
        engine.Play();

        var first = session.TakeSnapshot(folder, Now);
        var second = session.TakeSnapshot(folder, Now);

        Assert.Equal(Path.Combine(folder, "Movie.2026-2026-12-22-09-05-07.jpg"), first);
        Assert.Equal(Path.Combine(folder, "Movie.2026-2026-12-22-09-05-07 (2).jpg"), second);
        Assert.False(engine.IsPaused);
        Assert.True(engine.LastScreenshotHadSubtitles);

        session.ShowSnapshotSaved(first!, copied: true);
        Assert.Equal(folder, session.Shell.CaptureBanner.FolderPath);
        Assert.Contains("클립보드에 복사됨", session.Shell.CaptureBanner.Text, StringComparison.Ordinal);
        session.ShowSnapshotSaved(first!, copied: false);
        Assert.Equal(CaptureBannerKind.Failure, session.Shell.CaptureBanner.Kind);
        Assert.Equal(folder, session.Shell.CaptureBanner.FolderPath);
    }

    [Fact]
    public void The_banner_of_a_long_title_stays_short_and_keeps_the_time()
    {
        var (session, _) = Open();
        session.ShowSnapshotSaved(Path.Combine(_root, Snapshot.FileName(new string('가', 200), Now)), copied: false);
        var text = session.Shell.CaptureBanner.Text;
        Assert.True(text.Length <= UiCopy.SnapshotNotCopied.Length + PathDisplay.BannerMaxChars, text);
        Assert.EndsWith("2026-12-22-09-05-07.jpg", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_running_continuous_capture_blocks_it_and_draws_no_subtitles()
    {
        var (session, engine) = Open();
        engine.Duration = 100;
        session.SetCaptureFolder(Directory.CreateDirectory(Path.Combine(_root, "frames")).FullName);
        session.OpenCaptureSheet();
        session.Shell.Capture.Count = 3;
        var checks = 0;
        await session.RunStillCaptureAsync(() =>
        {
            checks++;
            Assert.False(session.CanSnapshot);
            Assert.Null(session.TakeSnapshot(_root, Now));
            return ValueTask.CompletedTask;
        });
        Assert.True(checks > 0);
        Assert.False(engine.LastScreenshotHadSubtitles);
        Assert.True(session.CanSnapshot);
    }

    [Fact]
    public void Nothing_open_does_nothing_and_a_failed_picture_says_so()
    {
        var empty = new FakeMediaEngine();
        var idle = new PlaybackSession(empty, Path.Combine(_root, "data"));
        Assert.False(idle.CanSnapshot);
        Assert.Null(idle.TakeSnapshot(_root, Now));

        var (session, engine) = Open();
        engine.FailScreenshot = true;
        Assert.Null(session.TakeSnapshot(_root, Now));
        Assert.Equal(UiCopy.SnapshotFailed, session.Shell.CaptureBanner.Text);
        Assert.Equal(CaptureBannerKind.Failure, session.Shell.CaptureBanner.Kind);
    }

    [Fact]
    public void A_youtube_video_is_saved_under_its_title_once_it_plays()
    {
        var engine = new FakeMediaEngine();
        var session = new PlaybackSession(engine, Path.Combine(_root, "data"), ytdlpResolver: () => "yt-dlp.exe");
        session.OpenUrl("https://www.youtube.com/watch?v=dQw4w9WgXcQ");
        Assert.False(session.CanSnapshot);

        engine.MediaTitle = "제목: 하나";
        engine.Seek(12);
        Assert.True(session.CanSnapshot);
        Assert.Equal("제목_ 하나-2026-12-22-09-05-07.jpg", Path.GetFileName(session.TakeSnapshot(_root, Now)));
        Assert.Equal(12, engine.Position);
    }

    [Fact]
    public void The_button_sits_left_of_download_and_stays_in_the_floating_controller()
    {
        var xaml = RepoSources.Read("src/VideoPlayer.App/MainWindow.xaml");
        var snapshot = xaml.IndexOf("x:Name=\"SnapshotButton\"", StringComparison.Ordinal);
        var download = xaml.IndexOf("x:Name=\"YouTubeDownloadButton\"", StringComparison.Ordinal);
        Assert.True(snapshot > 0 && snapshot < download);
        Assert.Contains("Material.PhotoCamera", xaml[snapshot..download], StringComparison.Ordinal);
        Assert.DoesNotContain("FullOnly", xaml[(snapshot - 40)..download], StringComparison.Ordinal);
    }

    [Fact]
    public void The_text_button_stands_beside_download()
    {
        var xaml = RepoSources.Read("src/VideoPlayer.App/MainWindow.xaml");
        var download = xaml.IndexOf("x:Name=\"YouTubeDownloadButton\"", StringComparison.Ordinal);
        var text = xaml.IndexOf("x:Name=\"YouTubeTextButton\"", StringComparison.Ordinal);
        var next = xaml.IndexOf("x:Name=\"OpenUrlButton\"", StringComparison.Ordinal);
        Assert.True(download > 0 && download < text && text < next);
        Assert.Contains("Material.Subtitles", xaml[text..next], StringComparison.Ordinal);
    }

    private (PlaybackSession Session, FakeMediaEngine Engine) Open()
    {
        var video = Path.Combine(_root, "Movie.2026.mp4");
        File.WriteAllBytes(video, [0]);
        var engine = new FakeMediaEngine();
        var session = new PlaybackSession(engine, Path.Combine(_root, "data"));
        Assert.True(session.Open(video).Success);
        return (session, engine);
    }
}
