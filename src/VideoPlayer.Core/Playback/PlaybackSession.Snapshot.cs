using VideoPlayer.Core.Capture;
using VideoPlayer.Core.Clip;
using VideoPlayer.Core.Safety;
using VideoPlayer.Core.Shell;

namespace VideoPlayer.Core.Playback;

public sealed partial class PlaybackSession
{
    /// <summary>Unlike 캡처 this also works for YouTube and other addresses: it reads the picture on screen and never moves the position.</summary>
    public bool CanSnapshot => Current is not null && Engine.IsOpen && !IsLoadingStream && !_capturing;

    /// <summary>Saves the current picture, subtitles included, without pausing. Returns the file, or null after showing why not.</summary>
    public string? TakeSnapshot(string folder, DateTime now)
    {
        if (!CanSnapshot || Current is not { } current)
        {
            return null;
        }

        var check = PathValidator.ValidateLocalFilePath(folder);
        if (check.Success && check.FullPath is not null)
        {
            try
            {
                Directory.CreateDirectory(check.FullPath);
                var path = ClipSave.UniquePath(Path.Combine(check.FullPath, Snapshot.FileName(SnapshotVideoName(current), now)));
                if (Engine.ScreenshotToFile(path, withSubtitles: true))
                {
                    return path;
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
            }
        }

        Shell.CaptureBanner.Show(CaptureBannerKind.Failure, UiCopy.SnapshotFailed);
        return null;
    }

    public void ShowSnapshotSaved(string path, bool copied)
    {
        Shell.CaptureBanner.Show(
            copied ? CaptureBannerKind.Info : CaptureBannerKind.Failure,
            string.Format(copied ? UiCopy.SnapshotSaved : UiCopy.SnapshotNotCopied, PathDisplay.Shorten(Path.GetFileName(path))));
        Shell.CaptureBanner.FolderPath = Path.GetDirectoryName(path);
    }

    private string SnapshotVideoName(MediaIdentity current)
    {
        if (IsYouTube)
        {
            return YouTubeTitle.IsResolved(Engine.MediaTitle, current.Path) ? TitleCaption : "youtube";
        }

        return Path.GetFileNameWithoutExtension(IsUrlSource ? OpenUrlRules.DisplayName(current.Path) : current.Path);
    }
}
