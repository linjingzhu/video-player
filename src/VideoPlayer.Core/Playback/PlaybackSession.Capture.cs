using VideoPlayer.Core.Capture;
using VideoPlayer.Core.Clip;
using VideoPlayer.Core.Library;
using VideoPlayer.Core.Media;
using VideoPlayer.Core.Safety;
using VideoPlayer.Core.Series;
using VideoPlayer.Core.Shell;
using VideoPlayer.Core.Subtitles;

namespace VideoPlayer.Core.Playback;

public sealed partial class PlaybackSession
{
    public void OpenCaptureSheet()
    {
        if ((IsUrlSource && !CanCapture) || _capturing)
        {
            return;
        }

        Shell.Capture.FolderPath = StillFrameCapture.ResolveFolder(
            string.IsNullOrWhiteSpace(Shell.Capture.FolderPath)
                ? Settings.CaptureFolder
                : Shell.Capture.FolderPath);
        Shell.CaptureBanner.Clear();
        // Neighbouring frames of a talk or lecture look the same, so a YouTube capture starts in seconds until the user picks a unit.
        Shell.Capture.DefaultUnit = IsYouTube ? CaptureIntervalUnit.Seconds : CaptureIntervalUnit.Frames;
        CloseSheets();
        Shell.Capture.Open = true;
    }

    public void CloseCaptureSheet() => Shell.Capture.Open = false;

    public void NudgeCaptureCount(int delta) => Shell.Capture.NudgeCount(delta);

    public void NudgeCaptureInterval(int delta) => Shell.Capture.NudgeInterval(delta);

    public void SetCaptureFormat(CaptureFormat format) => Shell.Capture.Format = format;

    public bool SetCaptureFolder(string path)
    {
        var check = PathValidator.ValidateLocalFilePath(path);
        if (!check.Success || check.FullPath is null)
        {
            return false;
        }

        RememberCaptureFolder(check.FullPath);
        return true;
    }

    private bool _captureStop;

    /// <summary>Stops a running continuous capture before its next frame. The pictures already saved stay.</summary>
    public void CancelCapture() => _captureStop = true;

    public CaptureRunResult RunStillCapture() => RunStillCaptureAsync().GetAwaiter().GetResult();

    /// <param name="breathe">Called between frames so that the window can draw the progress and take Esc. Without it the run is synchronous.</param>
    public async Task<CaptureRunResult> RunStillCaptureAsync(Func<ValueTask>? breathe = null)
    {
        if (_capturing)
        {
            return new CaptureRunResult(0, 0, false, true, false, CaptureBannerKind.None, "", []);
        }

        if (!CanCapture || Current is not { } current || !Engine.IsOpen)
        {
            var missing = new CaptureRunResult(
                StillFrameCapture.ClampCount(Shell.Capture.Count),
                0,
                false,
                Engine.IsPaused,
                false,
                CaptureBannerKind.Failure,
                UiCopy.CaptureNoMedia,
                []);
            ApplyCaptureBanner(missing);
            return missing;
        }

        _capturing = true;
        _captureStop = false;
        var requested = StillFrameCapture.ClampCount(Shell.Capture.Count);
        var shown = -1;

        async ValueTask<bool> KeepGoing(int saved)
        {
            if (saved != shown)
            {
                shown = saved;
                Shell.CaptureBanner.Show(CaptureBannerKind.Info, string.Format(UiCopy.CaptureRunning, saved, requested));
            }

            await breathe!();
            return !_captureStop;
        }

        try
        {
            Engine.Pause();
            Shell.IsPaused = true;
            Shell.Capture.Open = false;
            var result = await StillFrameCapture.RunAsync(
                Engine,
                new CaptureJob(
                    IsYouTube ? Snapshot.Stem(SnapshotVideoName(current)) : Path.GetFileNameWithoutExtension(current.Path),
                    Shell.Capture.FolderPath,
                    Shell.Capture.Count,
                    Shell.Capture.IntervalFrames,
                    Shell.Capture.Format,
                    Shell.Capture.Unit,
                    Streaming: IsYouTube),
                breathe is null ? null : KeepGoing);
            ApplyCaptureBanner(result);
            if (result.Saved > 0)
            {
                RememberCaptureFolder(Shell.Capture.FolderPath);
                if (result.BannerKind == CaptureBannerKind.None)
                {
                    Shell.CaptureBanner.Show(
                        CaptureBannerKind.Info,
                        string.Format(UiCopy.CaptureSavedBanner, result.Saved, PathDisplay.Shorten(Shell.Capture.FolderPath)));
                    Shell.CaptureBanner.FolderPath = Shell.Capture.FolderPath;
                }
                else if (result.Cancelled)
                {
                    Shell.CaptureBanner.FolderPath = Shell.Capture.FolderPath;
                }
            }

            SyncTransport();
            return result;
        }
        finally
        {
            _capturing = false;
        }
    }

    public void DismissCaptureBanner() => Shell.CaptureBanner.Clear();

    private void ApplyCaptureBanner(CaptureRunResult result)
        => Shell.CaptureBanner.Show(result.BannerKind, result.Banner);
}
