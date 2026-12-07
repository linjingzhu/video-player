using VideoPlayer.Core.Playback;
using VideoPlayer.Core.Shell;

namespace VideoPlayer.Tests;

public class YouTubeDownloadTests
{
    private const string Watch = "https://www.youtube.com/watch?v=abcdeFGHI_1";
    private const string ShortLink = "https://youtu.be/abcdeFGHI_1";
    private const string PlainFile = "https://example.com/video.mp4";
    private const string Destination = @"C:\videos\my file.mp4";
    private const string YtDlp = @"C:\tools\yt-dlp.exe";

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(PlainFile)]
    public void CanDownload_is_false_for_non_youtube_urls(string? pageUrl)
        => Assert.False(YouTubeDownload.CanDownload(pageUrl));

    [Theory]
    [InlineData(Watch)]
    [InlineData(ShortLink)]
    public void CanDownload_is_true_for_youtube_watch_and_short_links(string pageUrl)
        => Assert.True(YouTubeDownload.CanDownload(pageUrl));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Download_without_ytdlp_does_not_invoke_the_process(string? ytdlpPath)
    {
        var process = new RecordingProcess();

        var result = YouTubeDownload.Download(Watch, Destination, ytdlpPath, process);

        Assert.False(result.Success);
        Assert.Equal(UiCopy.YtDlpRequired, result.Status);
        Assert.Equal("yt-dlp 필요", result.Status);
        Assert.Equal(0, process.Calls);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(PlainFile)]
    public void Download_of_a_non_youtube_url_does_not_invoke_the_process(string? pageUrl)
    {
        var process = new RecordingProcess();

        var result = YouTubeDownload.Download(pageUrl!, Destination, YtDlp, process);

        Assert.False(result.Success);
        Assert.Equal(UiCopy.YouTubeLoadFailed, result.Status);
        Assert.Equal(0, process.Calls);
    }

    [Fact]
    public void Successful_process_receives_only_the_allowed_arguments()
    {
        var process = new RecordingProcess { ExitCode = 0 };

        var result = YouTubeDownload.Download(Watch, Destination, YtDlp, process);

        Assert.True(result.Success);
        Assert.Equal("", result.Status);
        Assert.Equal(YtDlp, process.Executable);
        Assert.Equal(["-o", Destination, "--no-playlist", Watch], process.Arguments);
        Assert.DoesNotContain(process.Arguments!, argument =>
            argument.Contains("cookies", StringComparison.OrdinalIgnoreCase)
            || argument.Contains("username", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Nonzero_exit_returns_failure()
    {
        var process = new RecordingProcess { ExitCode = 1 };

        var result = YouTubeDownload.Download(Watch, Destination, YtDlp, process);

        Assert.False(result.Success);
        Assert.Equal(UiCopy.YouTubeLoadFailed, result.Status);
        Assert.Equal(["-o", Destination, "--no-playlist", Watch], process.Arguments);
        Assert.DoesNotContain(process.Arguments!, argument =>
            argument.Contains("cookies", StringComparison.OrdinalIgnoreCase)
            || argument.Contains("username", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Blank_destination_does_not_invoke_the_process()
    {
        var process = new RecordingProcess();

        var result = YouTubeDownload.Download(Watch, "  ", YtDlp, process);

        Assert.False(result.Success);
        Assert.Equal("저장 위치가 없습니다.", result.Status);
        Assert.Equal(0, process.Calls);
    }

    [Fact]
    public void Process_exception_returns_failure()
    {
        var process = new RecordingProcess { Throw = true };

        var result = YouTubeDownload.Download(Watch, Destination, YtDlp, process);

        Assert.False(result.Success);
        Assert.Equal(UiCopy.YouTubeLoadFailed, result.Status);
        Assert.Equal(1, process.Calls);
    }

    private sealed class RecordingProcess : IYouTubeDownloadProcess
    {
        public int ExitCode { get; init; }

        public bool Throw { get; init; }

        public int Calls { get; private set; }

        public string? Executable { get; private set; }

        public IReadOnlyList<string>? Arguments { get; private set; }

        public int Run(string executable, IReadOnlyList<string> arguments)
        {
            Calls++;
            Executable = executable;
            Arguments = arguments;
            if (Throw)
            {
                throw new InvalidOperationException("yt-dlp");
            }

            return ExitCode;
        }
    }
}
