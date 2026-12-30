using System.IO;
using System.Net.Http;
using System.Windows;
using VideoPlayer.App.Clip;
using VideoPlayer.Core.Capture;
using VideoPlayer.Core.Clip;
using VideoPlayer.Core.Playback;
using VideoPlayer.Core.Shell;
using VideoPlayer.Core.Summary;
using VideoPlayer.Core.Transcripts;
using Path = System.IO.Path;

namespace VideoPlayer.App;

// 보기 > 요약 HTML 만들기: one self-contained page with a picture and a short summary for each part of the video.
// Everything runs on this computer (ffmpeg, whisper.cpp, a local Ollama); progress and the result use the clip banner.
public partial class MainWindow
{
    private static readonly HttpClient SummaryHttp = new() { Timeout = Timeout.InfiniteTimeSpan };

    private CancellationTokenSource? _summaryCts;

    private bool SummaryRunning => _summaryCts is not null;

    private bool SummarySupported => _session.Current is not null && (!_session.IsUrlSource || _session.IsYouTube);

    private async void SummaryMenu_Click(object sender, RoutedEventArgs e) => await StartSummaryAsync();

    private Task? _summaryRun;

    private void CancelSummary() => _summaryCts?.Cancel();

    private async Task StartSummaryAsync()
    {
        if (SummaryRunning)
        {
            ShowSummaryBanner(ClipBannerKind.Info, SummaryCopy.AlreadyRunning);
            return;
        }

        // Both report in the one banner and Esc ends what the banner names, so only one of them runs at a time.
        if (DownloadRunning)
        {
            ShowSummaryBanner(ClipBannerKind.Info, DownloadBusyText);
            return;
        }

        if (_session.Current is not { } current)
        {
            ShowSummaryBanner(ClipBannerKind.Failure, SummaryCopy.OpenFirst);
            return;
        }

        var videoId = _session.IsYouTube ? YouTubeUrl.TryGetVideoId(current.Path) : null;
        if (_session.IsUrlSource && videoId is null)
        {
            ShowSummaryBanner(ClipBannerKind.Failure, SummaryCopy.LocalOrYouTubeOnly);
            return;
        }

        var source = new SummarySource(
            videoId is null ? current.Path : null,
            videoId,
            videoId is null ? Path.GetFileNameWithoutExtension(current.Path) : _session.TitleCaption,
            _session.Shell.Transport.Duration,
            videoId is null ? _session.Shell.Subtitles.PrimaryPath : null);
        var folder = StillFrameCapture.ResolveFolder(_session.Settings.CaptureFolder);
        var environment = CreateSummaryEnvironment();

        using var cancel = new CancellationTokenSource();
        _summaryCts = cancel;
        var shown = "";
        void Show(string stage, double? fraction)
        {
            var text = SummaryCopy.Progress(stage, fraction);
            if (text == shown)
            {
                return;
            }

            shown = text;
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (SummaryRunning)
                {
                    ShowJobProgress(text);
                }
            }));
        }

        ShowJobProgress(SummaryCopy.Running, starting: true);
        SummaryRunResult result;
        try
        {
            var run = Task.Run(() => new VideoSummaryJob(environment).RunAsync(source, folder, Show, cancel.Token));
            _summaryRun = run;
            result = await run;
        }
        finally
        {
            _summaryCts = null;
        }

        if (_closing)
        {
            return;
        }

        if (result.Success && result.Path is not null)
        {
            var text = result.Status;
            ShowSummaryBanner(ClipBannerKind.Info, text, Path.GetDirectoryName(result.Path));
        }
        else
        {
            ShowSummaryBanner(result.Status == SummaryCopy.Cancelled ? ClipBannerKind.Info : ClipBannerKind.Failure, result.Status);
        }
    }

    private SummaryEnvironment CreateSummaryEnvironment()
    {
        var ytdlp = YtDlpLocator.ResolveFromEnvironment();
        var ffmpeg = FfmpegClipRunner.Find();
        var temp = Path.GetTempPath();
        var settings = _session.Settings;
        var modelPath = WhisperModel.ModelPath(_session.DataDirectory);
        return new SummaryEnvironment
        {
            Tools = ToolProcess.Instance,
            Ffmpeg = ffmpeg,
            YtDlp = ytdlp,
            WhisperProgram = WhisperModel.FindProgram(AppContext.BaseDirectory),
            ModelPath = modelPath,
            TempRoot = temp,
            FetchYouTube = (id, cancel) => new SubtitleExporter(YtDlpProcessRunner.Instance, ytdlp).FetchTranscript(id, cancel),
            ResolveModel = cancel => SummaryModelResolver.ResolveAsync(SummaryHttp, settings.OllamaUrl, settings.SummaryModel, cancel),
            // Both questions come up in the middle of watching, so a key meant for the video must not say yes.
            ConfirmWithoutModel = (why, _) => Dispatcher.InvokeAsync(() => ConfirmDialog.Ask(
                this,
                SummaryCopy.WithoutModelQuestion(why),
                SummaryCopy.WithoutModelYes,
                careful: true)).Task,
            ConfirmModelDownload = _ => Dispatcher.InvokeAsync(() => ConfirmDialog.Ask(
                this,
                SummaryCopy.ModelDownloadQuestion(WhisperModel.Name, WhisperModel.Bytes),
                SummaryCopy.ModelDownloadYes,
                careful: true)).Task,
            DownloadModel = (progress, cancel) => WhisperModel.DownloadAsync(SummaryHttp, modelPath, progress, cancel),
            Frames = ffmpeg is null ? null : new FfmpegFrames(ToolProcess.Instance, ffmpeg, temp)
        };
    }

    private string _jobText = "";

    /// <summary>
    /// What the running job says about itself, null when nothing runs. <see cref="ExpireBanners"/> puts it back after a short notice.
    /// A clip save and reading a playlist can run beside a download or a summary; those come first, because their text keeps changing.
    /// </summary>
    private string? RunningJobText
        => DownloadRunning || SummaryRunning ? _jobText
            : _clipSaving ? UiCopy.ClipSaving
            : _savingYouTubeList ? UiCopy.YouTubeListLoading
            : null;

    /// <summary>Remembers the job's text and shows it, unless a short notice (구간 시작, 반복, 회전) is on screen: that one gets its time first.</summary>
    private void ShowJobProgress(string text, bool starting = false)
    {
        var banner = _session.Shell.ClipBanner;
        var notice = !starting && banner.Visible && banner.Text != _jobText;
        _jobText = text;
        if (!notice)
        {
            ShowSummaryBanner(ClipBannerKind.Info, text);
        }
    }

    private void ShowSummaryBanner(ClipBannerKind kind, string text, string? folder = null)
    {
        _session.Shell.ClipBanner.Show(kind, text);
        _session.Shell.ClipBanner.FolderPath = folder;
        RefreshClipChrome();
    }
}
