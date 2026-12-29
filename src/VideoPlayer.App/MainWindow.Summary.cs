using System.IO;
using System.Net.Http;
using System.Windows;
using VideoPlayer.App.Clip;
using VideoPlayer.Core.Capture;
using VideoPlayer.Core.Clip;
using VideoPlayer.Core.Playback;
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
            _session.Shell.Transport.Duration);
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
                    ShowSummaryBanner(ClipBannerKind.Info, text);
                }
            }));
        }

        ShowSummaryBanner(ClipBannerKind.Info, SummaryCopy.Running);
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
            var text = result.Notes.Count > 0 ? $"{result.Status} · {result.Notes[0]}" : result.Status;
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
            FetchYouTube = id => new SubtitleExporter(YtDlpProcessRunner.Instance, ytdlp).FetchTranscript(id),
            ResolveModel = cancel => SummaryModelResolver.ResolveAsync(SummaryHttp, settings.OllamaUrl, settings.SummaryModel, cancel),
            // It comes up in the middle of watching, so a key meant for the video must not start a large download.
            ConfirmModelDownload = _ => Dispatcher.InvokeAsync(() => ConfirmDialog.Ask(
                this,
                SummaryCopy.ModelDownloadQuestion(WhisperModel.Name, WhisperModel.Bytes),
                SummaryCopy.ModelDownloadYes,
                careful: true)).Task,
            DownloadModel = (progress, cancel) => WhisperModel.DownloadAsync(SummaryHttp, modelPath, progress, cancel),
            Frames = ffmpeg is null ? null : new FfmpegFrames(ToolProcess.Instance, ffmpeg, temp)
        };
    }

    private void ShowSummaryBanner(ClipBannerKind kind, string text, string? folder = null)
    {
        _session.Shell.ClipBanner.Show(kind, text);
        _session.Shell.ClipBanner.FolderPath = folder;
        RefreshClipChrome();
    }
}
