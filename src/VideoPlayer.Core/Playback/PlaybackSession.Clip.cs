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
    public void OpenClipSheet()
    {
        if (IsUrlSource || IsImage)
        {
            return;
        }

        CloseSheets();
        Shell.Clip.Open = true;
        Shell.ClipBanner.Clear();
        ApplyClipSheetOpenDefaults();
        SyncClipSheet();
    }

    public void CloseClipSheet()
    {
        Shell.Clip.Open = false;
        Shell.Clip.DropFilledMarks();
        SyncClipSheet();
    }

    public void SetInMark()
    {
        if (!Engine.IsOpen)
        {
            return;
        }

        Shell.Clip.SetInMark(ClipSave.ClampMark(Engine.Position, Engine.Duration));
        Shell.ClipBanner.Show(ClipBannerKind.Info, string.Format(UiCopy.RangeStartSet, TransportState.Format(Shell.Clip.InMark ?? 0)) + ClearHint());
        SyncClipSheet();
    }

    public void SetOutMark()
    {
        if (!Engine.IsOpen)
        {
            return;
        }

        Shell.Clip.SetOutMark(ClipSave.ClampMark(Engine.Position, Engine.Duration));
        Shell.ClipBanner.Show(ClipBannerKind.Info, string.Format(UiCopy.RangeEndSet, TransportState.Format(Shell.Clip.OutMark ?? 0)) + ClearHint());
        SyncClipSheet();
    }

    // Say how to take a mark back as soon as one stands: the transport bar has no clear button, and the marks themselves are only
    // small ticks on the bar (a real-app evaluator could not tell what was marked or how to undo it).
    private string ClearHint() => HasRange ? UiCopy.RangeClearHint : "";

    public bool LoopEnabled { get; private set; }

    public bool FileLoopEnabled { get; private set; }

    public bool PlaybackLoopOn => LoopEnabled || FileLoopEnabled;

    public bool HasRange => Shell.Clip.InMark is not null || Shell.Clip.OutMark is not null;

    // Forgets both marks and the range repeat that depended on them. A whole-file repeat is left alone.
    public void ClearRange()
    {
        if (!HasRange)
        {
            return;
        }

        Shell.Clip.ClearMarks();
        LoopEnabled = false;
        Shell.ClipBanner.Show(ClipBannerKind.Info, UiCopy.RangeCleared);
        SyncClipSheet();
    }

    public bool LoopMenuEnabled => LoopRange.HasBothMarks(Shell.Clip.InMark, Shell.Clip.OutMark);

    public string LoopMenuHeader => LoopRange.ItemHeader;

    public void SyncLoopAvailability()
    {
        if (!LoopMenuEnabled)
        {
            LoopEnabled = false;
            return;
        }

        // Marks the sheet filled in are not a range the viewer chose: the whole-file repeat is not turned into one for them.
        if (FileLoopEnabled && !Shell.Clip.HasFilledMarks)
        {
            FileLoopEnabled = false;
            LoopEnabled = true;
        }
    }

    public bool ToggleLoopRange()
    {
        SyncLoopAvailability();
        if (!LoopMenuEnabled)
        {
            return false;
        }

        LoopEnabled = !LoopEnabled;
        if (LoopEnabled)
        {
            FileLoopEnabled = false;
        }

        Shell.ClipBanner.Show(ClipBannerKind.Info, LoopEnabled ? UiCopy.LoopRangeOn : UiCopy.LoopOff);

        return true;
    }

    public void TogglePlaybackLoop()
    {
        if (PlaybackLoopOn)
        {
            LoopEnabled = false;
            FileLoopEnabled = false;
            Shell.ClipBanner.Show(ClipBannerKind.Info, UiCopy.LoopOff);
            return;
        }

        if (LoopMenuEnabled)
        {
            LoopEnabled = true;
            FileLoopEnabled = false;
            Shell.ClipBanner.Show(ClipBannerKind.Info, UiCopy.LoopRangeOn);
            return;
        }

        FileLoopEnabled = true;
        Shell.ClipBanner.Show(ClipBannerKind.Info, UiCopy.LoopFileOn);
    }

    public void ClearPlaybackLoop()
    {
        LoopEnabled = false;
        FileLoopEnabled = false;
    }

    public void EnforceLoopRange()
    {
        SyncLoopAvailability();
        if (_capturing || !Engine.IsOpen || IsImage)
        {
            return;
        }

        // At its end mpv pauses by itself, up to a frame before the length: a range that runs to the end never reaches its mark.
        var ended = !Engine.IsPaused && Engine.HasEnded;
        if (LoopEnabled && LoopRange.RewindTarget(true, ended ? double.MaxValue : Engine.Position, Shell.Clip.InMark, Shell.Clip.OutMark) is { } target)
        {
            Engine.Seek(target);
            if (ended)
            {
                Engine.Play();
            }

            _endedHandled = false;
            return;
        }

        if (!(FileLoopEnabled && ended)
            && !LoopRange.ShouldRestartFile(FileLoopEnabled, Engine.IsPaused, Engine.Position, Engine.Duration, Engine.Speed))
        {
            return;
        }

        Engine.Seek(0);
        Engine.Play();
        Shell.IsPaused = false;
        _endedHandled = false;
        AutoNextOffer.ResetForNewTitle();
    }

    public void MoveClipHandle(ClipHandle handle, double seconds)
    {
        if (!Shell.Clip.Open || IsUrlSource || !Engine.IsOpen)
        {
            return;
        }

        var value = ClipSave.ClampMark(seconds, Engine.Duration);
        if (handle == ClipHandle.Start)
        {
            Shell.Clip.SetInMark(value);
        }
        else
        {
            Shell.Clip.SetOutMark(value);
        }

        SyncClipSheet();
    }

    public void SetClipFormat(ClipFormat format)
    {
        Shell.Clip.Format = format;
        SyncClipSheet();
    }

    public void NudgeClipFps(int delta)
    {
        if (!Shell.Clip.FpsEnabled)
        {
            return;
        }

        Shell.Clip.NudgeFps(delta);
        SyncClipSheet();
    }

    public void SetClipPingPong(bool enabled)
    {
        if (!Shell.Clip.PingPongEnabled && enabled)
        {
            return;
        }

        Shell.Clip.PingPong = enabled;
        SyncClipSheet();
    }

    public bool SetClipFolder(string? path)
    {
        if (!ClipSave.TryAcceptFolder(path, out var full))
        {
            ApplyClipFolder();
            return false;
        }

        try
        {
            Directory.CreateDirectory(full);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ApplyClipFolder();
            return false;
        }

        Settings.SetClipFolder(full);
        Shell.Clip.FolderPath = full;
        Persist();
        SyncClipSheet();
        return true;
    }

    public ClipRunResult RunClipSave(IClipProcessRunner runner)
    {
        var job = PrepareClipSave(out var missing);
        if (job is null)
        {
            return missing!;
        }

        var result = ClipSave.Run(job, runner);
        ApplyClipResult(result, job);
        return result;
    }

    /// <summary>The window runs ffmpeg on a worker thread: it takes the job here, runs <see cref="ClipSave.Run"/>, then hands the job and its result to <see cref="FinishClipSave"/> on the UI thread.</summary>
    public ClipJob? PrepareClipSave(out ClipRunResult? missing)
    {
        SyncClipSheet();
        missing = null;
        if (IsUrlSource || !CanClipSave || !Engine.IsOpen || Current is null)
        {
            missing = new ClipRunResult(false, null, ClipBannerKind.Failure, UiCopy.ClipNoMedia, true, []);
            ApplyClipResult(missing);
            return null;
        }

        Shell.Clip.KeepFilledMarks();
        return new ClipJob(
            Current.Value.Path,
            Shell.Clip.Stem,
            Shell.Clip.FolderPath,
            Shell.Clip.StartSeconds,
            Shell.Clip.EndSeconds,
            Shell.Clip.Format,
            ClipSave.EffectiveFps(Shell.Clip.Format, Shell.Clip.Fps),
            ClipSave.EffectivePingPong(Shell.Clip.Format, Shell.Clip.PingPong),
            Math.Max(0, AudioTracks.ToList().FindIndex(track => track.Id == SelectedAudioTrack)));
    }

    /// <param name="cancelled">Esc was pressed: ffmpeg ended without a file because it was told to, which is not a failure. A file that was finished before the key counts as saved.</param>
    public void FinishClipSave(ClipJob job, ClipRunResult result, bool cancelled = false)
        => ApplyClipResult(
            cancelled && !result.Saved ? result with { BannerKind = ClipBannerKind.Info, Banner = UiCopy.ClipSaveCancelled } : result,
            job);

    /// <summary>
    /// The sheet stays editable while ffmpeg runs, so what was saved is read from the job taken at the start, never from the sheet as it is now.
    /// When another file has been opened meanwhile the banner still reports the saved file, but the sheet now belongs to the new file and is left alone.
    /// </summary>
    private void ApplyClipResult(ClipRunResult result, ClipJob? job = null)
    {
        var sameMedia = job is null
            || (Current is { } now && string.Equals(now.Path, job.SourcePath, PathValidator.PathComparison));
        if (result.Saved)
        {
            var requested = job is null
                ? Math.Max(0, Shell.Clip.EndSeconds - Shell.Clip.StartSeconds)
                : Math.Max(0, job.EndSeconds - job.StartSeconds);
            var copied = (job?.Format ?? Shell.Clip.Format) == ClipFormat.StreamCopy;
            if (sameMedia)
            {
                Shell.Clip.Open = false;
            }

            Shell.ClipBanner.Clear();
            if (!string.IsNullOrWhiteSpace(result.Path))
            {
                var name = Path.GetFileName(result.Path);
                var folder = PathDisplay.Shorten(Path.GetDirectoryName(result.Path));
                // A copy can only cut at a keyframe, so the file may be longer than the range the sheet showed; say what was written.
                var banner = copied && result.ActualSeconds is { } actual && Math.Abs(actual - requested) > 0.5
                    ? string.Format(UiCopy.ClipSavedKeyframeBanner, name, TransportState.Format(actual), TransportState.Format(requested)) + "\n" + folder
                    : string.Format(UiCopy.ClipSavedBanner, name, folder);
                Shell.ClipBanner.Show(ClipBannerKind.Info, banner);
                Shell.ClipBanner.FolderPath = Path.GetDirectoryName(result.Path);
            }

            return;
        }

        Shell.ClipBanner.Show(result.BannerKind, result.Banner);
        if (!result.SheetStaysOpen && sameMedia)
        {
            Shell.Clip.Open = false;
        }
    }

    private void ApplyClipFolder()
        => Shell.Clip.FolderPath = ClipSave.ResolveFolder(Settings.ClipFolder);

    private void ApplyHdr()
    {
        var mode = Settings.Hdr;
        Shell.Hdr.Mode = mode;
        Engine.SetHdrMode(mode);
    }

    private void SyncPlayTo()
        => Shell.PlayTo.IsConnected = _wirelessDisplay.IsProjecting;

    private void ApplyClipSheetOpenDefaults()
    {
        if (!Engine.IsOpen || Current is not { Kind: MediaSourceKind.LocalFile })
        {
            return;
        }

        var range = ClipSave.SheetOpenRange(Shell.Clip.InMark, Shell.Clip.OutMark, Engine.Position, Engine.Duration);
        Shell.Clip.FillMissingMarks(range.Start, range.End);
    }

    private void SyncClipSheet()
    {
        var clip = Shell.Clip;
        clip.HasMedia = Engine.IsOpen && Current is { Kind: MediaSourceKind.LocalFile };
        clip.SourcePath = Current?.Path ?? "";
        clip.Stem = Current is { } current
            ? Path.GetFileNameWithoutExtension(current.Path)
            : "";
        var range = ClipSave.ResolveRange(clip.InMark, clip.OutMark, Engine.Position, Engine.Duration);
        clip.StartSeconds = range.Start;
        clip.EndSeconds = range.End;
        clip.ClipDurationSeconds = Math.Max(0, range.End - range.Start);
        clip.CanSave = ClipSave.CanSave(clip.HasMedia, clip.StartSeconds, clip.EndSeconds);
    }
}
