using VideoPlayer.Core.Capture;
using VideoPlayer.Core.Clip;
using VideoPlayer.Core.Library;
using VideoPlayer.Core.Media;
using VideoPlayer.Core.Safety;
using VideoPlayer.Core.Series;
using VideoPlayer.Core.Shell;
using VideoPlayer.Core.Skip;
using VideoPlayer.Core.Subtitles;

namespace VideoPlayer.Core.Playback;

public sealed partial class PlaybackSession
{
    public void OpenCaptureSheet()
    {
        if (IsUrlSource)
        {
            return;
        }

        Shell.Capture.FolderPath = StillFrameCapture.ResolveFolder(
            string.IsNullOrWhiteSpace(Shell.Capture.FolderPath)
                ? Settings.CaptureFolder
                : Shell.Capture.FolderPath);
        Shell.CaptureBanner.Clear();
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

    public CaptureRunResult RunStillCapture()
    {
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
        try
        {
            Engine.Pause();
            Shell.IsPaused = true;
            var result = StillFrameCapture.Run(
                Engine,
                new CaptureJob(
                    Path.GetFileNameWithoutExtension(current.Path),
                    Shell.Capture.FolderPath,
                    Shell.Capture.Count,
                    Shell.Capture.IntervalFrames,
                    Shell.Capture.Format));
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
            }

            Shell.Capture.Open = false;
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
