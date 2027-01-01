using VideoPlayer.Core.Playback;
using VideoPlayer.Core.Shell;
using VideoPlayer.Core.Summary;

namespace VideoPlayer.Tests;

public class YouTubeDownloadTests
{
    private const string Watch = "https://www.youtube.com/watch?v=abcdeFGHI_1";
    private const string ShortLink = "https://youtu.be/abcdeFGHI_1";
    private const string PlainFile = "https://example.com/video.mp4";
    private const string YtDlp = @"C:\tools\yt-dlp.exe";
    private const string Ffmpeg = @"C:\tools\ffmpeg.exe";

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
    public async Task Download_without_ytdlp_does_not_invoke_the_process(string? ytdlpPath)
    {
        using var folder = new TempFolder();
        var process = new FakeTools();

        var result = await YouTubeDownload.DownloadAsync(Request(folder, "a.mp4", ytdlpPath), process, CancellationToken.None);

        Assert.False(result.Success);
        Assert.Equal(UiCopy.YtDlpRequired, result.Status);
        Assert.Contains("yt-dlp.exe", result.Status, StringComparison.Ordinal);
        Assert.Contains("다시 풀어 주세요", result.Status, StringComparison.Ordinal);
        Assert.Empty(process.Calls);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(PlainFile)]
    public async Task Download_of_a_non_youtube_url_does_not_invoke_the_process(string? pageUrl)
    {
        using var folder = new TempFolder();
        var process = new FakeTools();

        var result = await YouTubeDownload.DownloadAsync(Request(folder, "a.mp4") with { PageUrl = pageUrl! }, process, CancellationToken.None);

        Assert.False(result.Success);
        Assert.Equal(UiCopy.YouTubeLoadFailed, result.Status);
        Assert.Empty(process.Calls);
    }

    [Fact]
    public async Task A_blank_destination_does_not_invoke_the_process()
    {
        var process = new FakeTools();

        var result = await YouTubeDownload.DownloadAsync(
            new YouTubeDownloadRequest(Watch, "  ", YtDlp), process, CancellationToken.None);

        Assert.False(result.Success);
        Assert.Equal("저장 위치가 없습니다.", result.Status);
        Assert.Empty(process.Calls);
    }

    [Fact]
    public void The_output_template_is_the_typed_name_plus_the_real_extension_and_the_format_asks_for_sound()
    {
        // Seen on a real download: "-o name.mp4" saved "name.mp4.webm", and a failed run left "name.mp4.f616.mp4", a picture without sound.
        var arguments = YouTubeDownload.BuildArguments(new YouTubeDownloadRequest(Watch, @"C:\videos\my file.mp4", YtDlp, Ffmpeg));

        Assert.Equal(
            [
                "--ignore-config", "-f", "bv*+ba/b", "--no-playlist", "--force-overwrites",
                "--newline", "--progress-template", YouTubeDownload.ProgressTemplate,
                "--merge-output-format", "mp4",
                "-S", "vcodec:h264,res,acodec:m4a",
                "--ffmpeg-location", Ffmpeg,
                "-o", @"C:\videos\my file.%(ext)s",
                Watch
            ],
            arguments);
    }

    [Theory]
    [InlineData("[ieseo]  42.5%", 42.5)]
    [InlineData("[ieseo] 100.0%", 100.0)]
    [InlineData("[ieseo]   0.0%", 0.0)]
    [InlineData("[download] Destination: x.mp4", null)]
    [InlineData("[ieseo] N/A%", null)]
    [InlineData("", null)]
    public void A_progress_line_gives_its_percent_and_any_other_line_gives_none(string line, double? expected)
        => Assert.Equal(expected, YouTubeDownload.ParseProgress(line));

    [Fact]
    public async Task Progress_is_reported_while_yt_dlp_runs()
    {
        var seen = new List<double>();
        var process = new FakeTools { ExitCode = 1, OutputLines = ["[download] Destination: a.mp4", "[ieseo]  10.0%", "[ieseo]  55.5%"] };

        await YouTubeDownload.DownloadAsync(
            new YouTubeDownloadRequest(Watch, Path.Combine(Path.GetTempPath(), "ieseo-progress-test.mp4"), YtDlp, OnProgress: seen.Add),
            process, CancellationToken.None);

        Assert.Equal([10.0, 55.5], seen);
    }

    [Fact]
    public void A_section_says_that_there_is_no_percentage_until_a_real_one_arrives()
    {
        Assert.Equal("유튜브 영상을 다운로드하는 중 · 취소는 Esc · 0%", YouTubeDownload.ProgressText(0));
        Assert.Equal("유튜브 영상을 다운로드하는 중 · 취소는 Esc · 43%", YouTubeDownload.ProgressText(42.6));
        Assert.Equal("구간을 다운로드하는 중 · 끝날 때까지 진행률이 나오지 않습니다 · 취소는 Esc", YouTubeDownload.ProgressText(null));

        var code = RepoSources.Read(Path.Combine("src", "VideoPlayer.App", "MainWindow.Download.cs"));
        Assert.Contains("_downloadPercent = range is null ? 0 : null;", code, StringComparison.Ordinal);
        Assert.Contains("if (!DownloadRunning || (_downloadPercent is null && percent <= 0))", code, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(@"C:\v\clip.mkv", "mkv", false)]
    [InlineData(@"C:\v\clip.webm", "webm", false)]
    [InlineData(@"C:\v\clip.MP4", "mp4", true)]
    public void The_chosen_container_sets_the_merge_format_and_only_mp4_prefers_h264_and_aac(string destination, string container, bool sorted)
    {
        var arguments = YouTubeDownload.BuildArguments(new YouTubeDownloadRequest(Watch, destination, YtDlp));

        Assert.Equal(container, arguments[arguments.ToList().IndexOf("--merge-output-format") + 1]);
        Assert.Equal(sorted, arguments.Contains("-S"));
        Assert.DoesNotContain("--ffmpeg-location", arguments);
    }

    [Fact]
    public void A_name_with_no_container_extension_or_with_a_percent_sign_stays_a_literal_template()
    {
        var plain = YouTubeDownload.BuildArguments(new YouTubeDownloadRequest(Watch, @"C:\v\my.clip", YtDlp));
        Assert.Equal(@"C:\v\my.clip.%(ext)s", plain[plain.ToList().IndexOf("-o") + 1]);
        Assert.DoesNotContain("--merge-output-format", plain);

        var percent = YouTubeDownload.BuildArguments(new YouTubeDownloadRequest(Watch, @"C:\v\100% real.mp4", YtDlp));
        Assert.Equal(@"C:\v\100%% real.%(ext)s", percent[percent.ToList().IndexOf("-o") + 1]);
    }

    [Fact]
    public void A_marked_section_is_cut_and_no_argument_carries_credentials()
    {
        Assert.False(YouTubeDownload.CanDownloadSection(Watch, null, 20));
        Assert.False(YouTubeDownload.CanDownloadSection(Watch, 10, 10.5));
        Assert.True(YouTubeDownload.CanDownloadSection(Watch, 10, 70));
        Assert.Equal("*0:00:10.000-0:01:10.000", YouTubeDownload.SectionSpec(10, 70));

        var arguments = YouTubeDownload.BuildArguments(new YouTubeDownloadRequest(Watch, @"C:\v\a.mp4", YtDlp, null, 10, 70));

        var at = arguments.ToList().IndexOf("--download-sections");
        Assert.Equal("*0:00:10.000-0:01:10.000", arguments[at + 1]);
        Assert.Equal("--force-keyframes-at-cuts", arguments[at + 2]);
        Assert.DoesNotContain(arguments, argument =>
            argument.Contains("cookie", StringComparison.OrdinalIgnoreCase)
            || argument.Contains("username", StringComparison.OrdinalIgnoreCase)
            || argument.Contains("password", StringComparison.OrdinalIgnoreCase)
            || argument.Contains("netrc", StringComparison.OrdinalIgnoreCase)
            || argument.Contains("add-header", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task A_section_shorter_than_a_second_is_refused_before_yt_dlp_runs()
    {
        using var folder = new TempFolder();
        var process = new FakeTools();

        var result = await YouTubeDownload.DownloadAsync(Request(folder, "a.mp4") with { StartSeconds = 20, EndSeconds = 20 }, process, CancellationToken.None);

        Assert.False(result.Success);
        Assert.Equal(YouTubeDownload.NeedsRange, result.Status);
        Assert.Empty(process.Calls);
    }

    [Fact]
    public async Task A_finished_download_returns_the_saved_file_and_warns_when_it_has_no_sound_track()
    {
        using var folder = new TempFolder();
        var process = new FakeTools
        {
            OnYtDlp = output => File.WriteAllText(System.IO.Path.Combine(output, "a.mp4"), "video"),
            FfmpegReport = "Stream #0:0: Video: h264"
        };

        var result = await YouTubeDownload.DownloadAsync(Request(folder, "a.mp4"), process, CancellationToken.None);

        Assert.True(result.Success);
        Assert.Equal(folder.Path("a.mp4"), result.Path);
        Assert.Equal(YouTubeDownload.NoAudioNotice, result.Notice);
        Assert.Equal(2, process.Calls.Count);
    }

    [Fact]
    public async Task A_file_with_sound_gets_no_notice_and_the_file_may_carry_the_merged_container()
    {
        using var folder = new TempFolder();
        var process = new FakeTools
        {
            OnYtDlp = output => File.WriteAllText(System.IO.Path.Combine(output, "a.mkv"), "video"),
            FfmpegReport = "Stream #0:0: Video: h264\nStream #0:1: Audio: aac"
        };

        var result = await YouTubeDownload.DownloadAsync(Request(folder, "a.mp4"), process, CancellationToken.None);

        Assert.True(result.Success);
        Assert.Equal(folder.Path("a.mkv"), result.Path);
        Assert.Null(result.Notice);
    }

    [Fact]
    public async Task A_failed_run_deletes_the_pieces_it_left_and_never_a_finished_file()
    {
        using var folder = new TempFolder();
        File.WriteAllText(folder.Path("other.mp4"), "unrelated");
        var process = new FakeTools
        {
            ExitCode = 1,
            StdErr = "ERROR: unable to download video data: HTTP Error 403: Forbidden",
            OnYtDlp = output =>
            {
                File.WriteAllText(System.IO.Path.Combine(output, "a.f616.mp4"), "video only");
                File.WriteAllText(System.IO.Path.Combine(output, "a.f251.webm.part"), "half");
                File.WriteAllText(System.IO.Path.Combine(output, "a.ytdl"), "state");
            }
        };

        var result = await YouTubeDownload.DownloadAsync(Request(folder, "a.mp4"), process, CancellationToken.None);

        Assert.False(result.Success);
        Assert.Equal(YouTubeDownload.Refused, result.Status);
        Assert.Equal(new[] { "other.mp4" }, Directory.GetFiles(folder.Root).Select(file => System.IO.Path.GetFileName(file)!).ToArray());
    }

    [Fact]
    public async Task Another_failure_says_it_failed_and_a_missing_file_after_success_is_a_failure_too()
    {
        using var folder = new TempFolder();

        var failed = await YouTubeDownload.DownloadAsync(Request(folder, "a.mp4"), new FakeTools { ExitCode = 1, StdErr = "ERROR: Video unavailable" }, CancellationToken.None);
        Assert.Equal(YouTubeDownload.Failed, failed.Status);

        var empty = await YouTubeDownload.DownloadAsync(Request(folder, "a.mp4"), new FakeTools(), CancellationToken.None);
        Assert.False(empty.Success);
        Assert.Equal(YouTubeDownload.NoFileProduced, empty.Status);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_run_that_does_not_finish_keeps_the_file_that_was_there(bool cancelled)
    {
        using var folder = new TempFolder();
        File.WriteAllText(folder.Path("a.mp4"), "old");
        var process = new FakeTools
        {
            ExitCode = 1,
            Cancelled = cancelled,
            OnYtDlp = output => File.WriteAllText(System.IO.Path.Combine(output, "a.mp4.part"), "half")
        };

        await YouTubeDownload.DownloadAsync(Request(folder, "a.mp4"), process, CancellationToken.None);

        Assert.Equal("old", File.ReadAllText(folder.Path("a.mp4")));
        Assert.Equal(folder.Path("a.mp4"), Assert.Single(Directory.GetFileSystemEntries(folder.Root)));
    }

    [Fact]
    public async Task A_finished_run_replaces_the_old_file_and_leaves_no_work_folder()
    {
        using var folder = new TempFolder();
        File.WriteAllText(folder.Path("a.mp4"), "old");
        var process = new FakeTools { OnYtDlp = output => File.WriteAllText(System.IO.Path.Combine(output, "a.mp4"), "new") };

        var result = await YouTubeDownload.DownloadAsync(Request(folder, "a.mp4"), process, CancellationToken.None);

        Assert.Equal(folder.Path("a.mp4"), result.Path);
        Assert.Equal("new", File.ReadAllText(folder.Path("a.mp4")));
        Assert.Equal(folder.Path("a.mp4"), Assert.Single(Directory.GetFileSystemEntries(folder.Root)));
    }

    [Fact]
    public async Task Cancelling_stops_the_run_cleans_up_and_is_reported_as_a_cancel()
    {
        using var folder = new TempFolder();
        using var cancel = new CancellationTokenSource();
        var process = new FakeTools
        {
            Cancelled = true,
            OnYtDlp = output =>
            {
                File.WriteAllText(System.IO.Path.Combine(output, "a.f616.mp4"), "video only");
                cancel.Cancel();
            }
        };

        var result = await YouTubeDownload.DownloadAsync(Request(folder, "a.mp4"), process, cancel.Token);

        Assert.False(result.Success);
        Assert.True(result.Cancelled);
        Assert.Equal(YouTubeDownload.CancelledStatus, result.Status);
        Assert.Empty(Directory.GetFiles(folder.Root));
    }

    [Theory]
    [InlineData("a.f616.mp4", true)]
    [InlineData("a.f251.webm", true)]
    [InlineData("a.mp4.part", true)]
    [InlineData("a.f251.webm.part", true)]
    [InlineData("a.ytdl", true)]
    [InlineData("a.temp.mp4", true)]
    [InlineData("a.mp4", false)]
    [InlineData("a.mkv", false)]
    [InlineData("a.webm", false)]
    [InlineData("a.final.mp4", false)]
    public void Only_the_loose_pieces_of_a_download_count_as_partial(string name, bool partial)
        => Assert.Equal(partial, YouTubeDownload.IsPartialFile(name));

    private static YouTubeDownloadRequest Request(TempFolder folder, string file, string? ytdlp = YtDlp)
        => new(Watch, folder.Path(file), ytdlp, Ffmpeg);

    private sealed class TempFolder : IDisposable
    {
        public string Root { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "ieseo-ytdl-" + Guid.NewGuid().ToString("N"));

        public TempFolder() => Directory.CreateDirectory(Root);

        public string Path(string name) => System.IO.Path.Combine(Root, name);

        public void Dispose()
        {
            if (Directory.Exists(Root))
            {
                Directory.Delete(Root, true);
            }
        }
    }

    private sealed class FakeTools : IToolProcess
    {
        public List<(string Executable, IReadOnlyList<string> Arguments)> Calls { get; } = [];

        public int ExitCode { get; init; }

        public string StdErr { get; init; } = "";

        public bool Cancelled { get; init; }

        public Action<string>? OnYtDlp { get; init; }

        public string[] OutputLines { get; init; } = [];

        public string FfmpegReport { get; init; } = "Stream #0:1: Audio: aac";

        public Task<ToolResult> RunAsync(
            string executable,
            IReadOnlyList<string> arguments,
            CancellationToken cancel,
            Action<string>? onErrorLine = null,
            TimeSpan? timeout = null,
            Action<string>? onOutputLine = null)
        {
            Calls.Add((executable, arguments));
            if (executable == Ffmpeg)
            {
                return Task.FromResult(new ToolResult(1, "", FfmpegReport));
            }

            OnYtDlp?.Invoke(System.IO.Path.GetDirectoryName(arguments[arguments.ToList().IndexOf("-o") + 1])!);
            foreach (var line in OutputLines)
            {
                onOutputLine?.Invoke(line);
            }

            return Task.FromResult(new ToolResult(ExitCode, "", StdErr, Cancelled));
        }
    }
}
