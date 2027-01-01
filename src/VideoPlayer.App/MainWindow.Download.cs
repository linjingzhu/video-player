using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Forms;
using VideoPlayer.App.Clip;
using VideoPlayer.Core.Capture;
using VideoPlayer.Core.Clip;
using VideoPlayer.Core.Playback;
using VideoPlayer.Core.Shell;
using VideoPlayer.Core.Summary;
using VideoPlayer.Core.Transcripts;
using Path = System.IO.Path;

namespace VideoPlayer.App;

// 유튜브 다운로드: the menu rows (whole video, marked section) and the download button on the controller.
// yt-dlp runs off the UI thread with the clip banner for progress; Esc cancels and a cancelled or failed run leaves no loose pieces.
public partial class MainWindow
{
    private const string DownloadBusyText = "다른 작업이 진행 중입니다.";

    private CancellationTokenSource? _downloadCts;
    private double? _downloadPercent;
    private Task? _downloadRun;

    /// <summary>
    /// yt-dlp reports from its own thread; the bar and the text follow on the UI thread. A video and an audio stream each run 0 to 100, so the bar passes twice.
    /// A section runs through ffmpeg and stays at 0 until it is done: no bar and no percent until there is a real one.
    /// </summary>
    private void ReportDownloadProgress(double percent)
        => Dispatcher.BeginInvoke(new Action(() =>
        {
            if (!DownloadRunning || (_downloadPercent is null && percent <= 0))
            {
                return;
            }

            _downloadPercent = percent;
            ShowJobProgress(YouTubeDownload.ProgressText(percent));
        }));

    private bool DownloadRunning => _downloadCts is not null;

    private void CancelDownload() => _downloadCts?.Cancel();

    private async void YouTubeDownload_Click(object sender, RoutedEventArgs e) => await StartYouTubeDownloadAsync(section: false);

    private async void YouTubeSectionDownload_Click(object sender, RoutedEventArgs e) => await StartYouTubeDownloadAsync(section: true);

    /// <summary>The controller's button: the marked section when there is one, else the whole video.</summary>
    private async void YouTubeDownloadButton_Click(object sender, RoutedEventArgs e)
        => await StartYouTubeDownloadAsync(section: MarkedSection() is not null);

    /// <summary>The button beside the download: the subtitles of the video that plays, saved as one text file like the YouTube list does.</summary>
    private async void YouTubeTextButton_Click(object sender, RoutedEventArgs e)
    {
        var path = _session.Current?.Path;
        if (!YouTubeDownload.CanDownload(path) || YouTubeUrl.TryGetVideoId(path!) is not { } id)
        {
            return;
        }

        if (DownloadRunning || SummaryRunning)
        {
            ShowSummaryBanner(ClipBannerKind.Info, DownloadBusyText);
            return;
        }

        var ytdlp = YtDlpLocator.ResolveFromEnvironment();
        if (string.IsNullOrWhiteSpace(ytdlp))
        {
            _session.Shell.Status.Fail(UiCopy.YtDlpRequired);
            RefreshShell();
            return;
        }

        var title = StillFrameCapture.SanitizeStem(_session.TitleCaption);
        using var dialog = new SaveFileDialog
        {
            Title = "자막을 텍스트로 저장",
            FileName = title == "capture" ? "youtube" : title,
            Filter = "텍스트 (*.txt)|*.txt",
            DefaultExt = "txt",
            AddExtension = true,
            OverwritePrompt = true
        };
        if (dialog.ShowDialog(DialogOwner) != System.Windows.Forms.DialogResult.OK)
        {
            return;
        }

        var destination = dialog.FileName;
        using var cancel = new CancellationTokenSource();
        _downloadCts = cancel;
        _downloadPercent = null;
        ShowJobProgress("자막을 가져오는 중입니다. 취소는 Esc.", starting: true);
        string? failure;
        try
        {
            var exporter = new SubtitleExporter(YtDlpProcessRunner.Instance, ytdlp);
            var run = Task.Run(() => exporter.SaveTo(id, destination, cancel.Token), cancel.Token);
            _downloadRun = run;
            failure = await run;
        }
        catch (OperationCanceledException)
        {
            failure = "자막 저장을 취소했습니다.";
        }
        finally
        {
            _downloadCts = null;
        }

        if (_closing)
        {
            return;
        }

        if (failure is null)
        {
            ShowSummaryBanner(ClipBannerKind.Info, $"저장했습니다: {Path.GetFileName(destination)}", Path.GetDirectoryName(destination));
        }
        else
        {
            ShowSummaryBanner(cancel.IsCancellationRequested ? ClipBannerKind.Info : ClipBannerKind.Failure, failure);
        }
    }

    private (double Start, double End)? MarkedSection()
    {
        var clip = _session.Shell.Clip;
        return YouTubeDownload.IsSection(clip.InMark, clip.OutMark) ? (clip.InMark!.Value, clip.OutMark!.Value) : null;
    }

    private async Task StartYouTubeDownloadAsync(bool section)
    {
        var path = _session.Current?.Path;
        if (!YouTubeDownload.CanDownload(path))
        {
            return;
        }

        if (DownloadRunning || SummaryRunning)
        {
            ShowSummaryBanner(ClipBannerKind.Info, DownloadRunning ? "이미 다운로드하는 중입니다. 취소는 Esc." : DownloadBusyText);
            return;
        }

        (double Start, double End)? range = null;
        if (section)
        {
            range = MarkedSection();
            if (range is null)
            {
                _session.Shell.Status.Fail(YouTubeDownload.NeedsRange);
                RefreshShell();
                return;
            }
        }

        var ytdlp = YtDlpLocator.ResolveFromEnvironment();
        if (string.IsNullOrWhiteSpace(ytdlp))
        {
            _session.Shell.Status.Fail(UiCopy.YtDlpRequired);
            RefreshShell();
            return;
        }

        var title = StillFrameCapture.SanitizeStem(_session.TitleCaption);
        using var dialog = new SaveFileDialog
        {
            Title = section ? "구간 다운로드" : "유튜브 다운로드",
            FileName = (title == "capture" ? "youtube" : title) + (range is null ? "" : "-구간"),
            Filter = "MP4 (어디서나 재생)|*.mp4|MKV|*.mkv|WebM|*.webm",
            DefaultExt = "mp4",
            AddExtension = true,
            OverwritePrompt = true
        };
        if (dialog.ShowDialog(DialogOwner) != System.Windows.Forms.DialogResult.OK)
        {
            return;
        }

        var request = new YouTubeDownloadRequest(
            path!,
            dialog.FileName,
            ytdlp,
            FfmpegClipRunner.Find(),
            range?.Start,
            range?.End,
            OnProgress: ReportDownloadProgress);

        using var cancel = new CancellationTokenSource();
        _downloadCts = cancel;
        _downloadPercent = range is null ? 0 : null;
        ShowJobProgress(YouTubeDownload.ProgressText(_downloadPercent), starting: true);
        YouTubeDownloadResult result;
        try
        {
            var run = YouTubeDownload.DownloadAsync(request, ToolProcess.Instance, cancel.Token);
            _downloadRun = run;
            result = await run;
        }
        finally
        {
            _downloadCts = null;
            _downloadPercent = null;
        }

        if (_closing)
        {
            return;
        }

        if (result.Success && result.Path is not null)
        {
            var name = Path.GetFileName(result.Path);
            var text = result.Notice is null ? $"다운로드를 마쳤습니다: {name}" : $"다운로드를 마쳤습니다: {name} · {result.Notice}";
            ShowSummaryBanner(result.Notice is null ? ClipBannerKind.Info : ClipBannerKind.Failure, text, Path.GetDirectoryName(result.Path));
        }
        else
        {
            ShowSummaryBanner(result.Cancelled ? ClipBannerKind.Info : ClipBannerKind.Failure, result.Status);
        }
    }

    private bool _closing;

    /// <summary>다른 이름으로 저장: shares the banner, the bar and Esc with the YouTube download, so only one of them runs at a time.</summary>
    private async Task SaveCurrentUrlAsync(string destination)
    {
        using var cancel = new CancellationTokenSource();
        _downloadCts = cancel;
        ShowJobProgress(UiCopy.SaveAsRunning, starting: true);
        UrlSaveResult result;
        try
        {
            result = await _session.SaveAsAsync(destination, ReportSaveProgress, cancel: cancel.Token);
        }
        finally
        {
            _downloadCts = null;
            _downloadPercent = null;
        }

        if (result.Success && result.Path is not null)
        {
            ShowSummaryBanner(ClipBannerKind.Info, string.Format(UiCopy.SaveAsDone, Path.GetFileName(result.Path)), Path.GetDirectoryName(result.Path));
        }
        else if (result.Cancelled)
        {
            ShowSummaryBanner(ClipBannerKind.Info, result.Status);
        }
        else
        {
            // The reason is in the status line; only the progress has to go.
            _session.Shell.ClipBanner.Clear();
        }

        RefreshShell();
    }

    private void ReportSaveProgress(UrlGetProgress progress)
        => Dispatcher.BeginInvoke(new Action(() =>
        {
            if (!DownloadRunning)
            {
                return;
            }

            _downloadPercent = progress.Total > 0 ? Math.Min(100d, progress.Received * 100d / progress.Total.Value) : null;
            var amount = _downloadPercent is { } percent ? $"{percent:0}%" : $"{progress.Received / 1048576d:0}MB";
            ShowJobProgress($"{UiCopy.SaveAsRunning} · {amount}");
        }));

    /// <summary>The YouTube mark in the title bar and the controller's download button show only for a YouTube video.</summary>
    private void UpdateYouTubeChrome()
    {
        var youtube = _session.Current is not null && _session.IsYouTube;
        YouTubeMark.Visibility = youtube ? Visibility.Visible : Visibility.Collapsed;
        YouTubeDownloadButton.Visibility = youtube ? Visibility.Visible : Visibility.Collapsed;
        YouTubeTextButton.Visibility = YouTubeDownloadButton.Visibility;
        if (!youtube)
        {
            return;
        }

        var tip = MarkedSection() is { } range
            ? $"구간 다운로드 ({Clock(range.Start)}–{Clock(range.End)})"
            : "유튜브 다운로드 (전체)";
        YouTubeDownloadButton.ToolTip = tip;
        AutomationProperties.SetName(YouTubeDownloadButton, tip);
    }

    private static string Clock(double seconds)
    {
        var span = TimeSpan.FromSeconds(Math.Max(0, seconds));
        return span.TotalHours >= 1 ? $"{(int)span.TotalHours}:{span.Minutes:00}:{span.Seconds:00}" : $"{span.Minutes:00}:{span.Seconds:00}";
    }
}
