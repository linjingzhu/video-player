using VideoPlayer.Core.Clip;
using VideoPlayer.Core.Playback;
using VideoPlayer.Core.Safety;
using VideoPlayer.Core.Shell;

namespace VideoPlayer.Core.Capture;

public enum CaptureFormat
{
    Png,
    Jpg,
    Webp
}

public enum CaptureIntervalUnit
{
    Frames,
    Seconds
}

public enum CaptureBannerKind
{
    None,
    Info,
    Failure
}

public static class CaptureFormats
{
    public static IReadOnlyList<CaptureFormat> All { get; } =
        [CaptureFormat.Png, CaptureFormat.Jpg, CaptureFormat.Webp];

    public static string Extension(CaptureFormat format)
        => format switch
        {
            CaptureFormat.Jpg => "jpg",
            CaptureFormat.Webp => "webp",
            _ => "png"
        };

    public static string SpokenName(CaptureFormat format) => $"{Extension(format)} 형식";

    public static CaptureFormat Parse(string? value)
    {
        if (string.Equals(value, "jpg", StringComparison.OrdinalIgnoreCase)
            || string.Equals(value, "jpeg", StringComparison.OrdinalIgnoreCase))
        {
            return CaptureFormat.Jpg;
        }

        if (string.Equals(value, "webp", StringComparison.OrdinalIgnoreCase))
        {
            return CaptureFormat.Webp;
        }

        return CaptureFormat.Png;
    }

    public static int Quality(CaptureFormat format)
        => format switch
        {
            CaptureFormat.Jpg => StillFrameCapture.JpegQuality,
            CaptureFormat.Webp => StillFrameCapture.WebpQuality,
            _ => 100
        };
}

public sealed record CaptureJob(
    string Stem,
    string FolderPath,
    int Count,
    int IntervalFrames,
    CaptureFormat Format,
    CaptureIntervalUnit Unit = CaptureIntervalUnit.Frames,
    bool Streaming = false);

public sealed record CaptureRunResult(
    int Requested,
    int Saved,
    bool HitEnd,
    bool Paused,
    bool NeedsConfirm,
    CaptureBannerKind BannerKind,
    string Banner,
    IReadOnlyList<string> Files,
    bool Cancelled = false);

/// <summary>Still-frame capture only. Not video segment save.</summary>
public static class StillFrameCapture
{
    public const int MinCount = 1;
    public const int MaxCount = 999;
    public const int DefaultCount = 1;
    public const int MinInterval = 1;
    public const int MaxInterval = 999;
    public const int DefaultInterval = 1;
    public const int ConfirmAt = 60;
    public const int JpegQuality = 90;
    public const int WebpQuality = 80;
    /// <summary>How long one picture of a stream may take to load before the run gives up.</summary>
    public static readonly TimeSpan LoadWait = TimeSpan.FromSeconds(20);

    /// <summary>The name Korean Windows shows for the folder; on the disk it is Pictures.</summary>
    public const string PicturesLabel = "사진";
    private const string PicturesFolder = "Pictures";
    public const CaptureFormat DefaultFormat = CaptureFormat.Png;

    public static bool NeedsConfirm(int count) => ClampCount(count) >= ConfirmAt;

    public static int ClampCount(int count) => Math.Clamp(count, MinCount, MaxCount);

    public static int ClampInterval(int interval) => Math.Clamp(interval, MinInterval, MaxInterval);

    public static string EofBanner(int requested, int saved)
        => string.Format(UiCopy.CaptureEofBanner, ClampCount(requested), Math.Max(0, saved));

    public static string ResolveFolder(string? lastUsed)
    {
        if (string.IsNullOrWhiteSpace(lastUsed))
        {
            return DefaultFolderPath();
        }

        var check = PathValidator.ValidateLocalFilePath(lastUsed);
        if (!check.Success || check.FullPath is null || !Directory.Exists(check.FullPath))
        {
            return DefaultFolderPath();
        }

        return check.FullPath;
    }

    public static string DefaultFolderPath()
    {
        var pictures = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
        if (!string.IsNullOrWhiteSpace(pictures)
            && !PathsEqual(pictures, Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)))
        {
            return pictures;
        }

        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return string.IsNullOrWhiteSpace(home)
            ? PicturesFolder
            : Path.Combine(home, PicturesFolder);
    }

    public static string FolderLabel(string? folderPath)
    {
        if (string.IsNullOrWhiteSpace(folderPath))
        {
            return PicturesLabel;
        }

        if (PathsEqual(folderPath, DefaultFolderPath()))
        {
            return PicturesLabel;
        }

        var pictures = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
        if (!string.IsNullOrWhiteSpace(pictures)
            && PathsEqual(folderPath, pictures))
        {
            return PicturesLabel;
        }

        var name = Path.GetFileName(folderPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        return string.IsNullOrWhiteSpace(name) ? PicturesLabel : name;
    }

    public static string FileName(string? stem, TimeSpan position, int index, CaptureFormat format)
    {
        var safe = SanitizeStem(stem);
        return $"{safe}_{Clock(position)}_{Math.Max(1, index):0000}.{CaptureFormats.Extension(format)}";
    }

    public static string Clock(TimeSpan position)
    {
        if (position < TimeSpan.Zero || double.IsNaN(position.TotalSeconds))
        {
            position = TimeSpan.Zero;
        }

        var hours = (int)Math.Floor(position.TotalHours);
        return $"{hours:00}{position.Minutes:00}{position.Seconds:00}";
    }

    public static string SanitizeStem(string? stem)
    {
        var cleaned = FileNameSanitizer.ForDisplay(string.IsNullOrWhiteSpace(stem) ? "capture" : stem);
        if (cleaned is "(이름 없음)" or "capture")
        {
            return "capture";
        }

        return cleaned.TrimEnd('…').Trim();
    }

    public static CaptureRunResult Run(IMediaEngine engine, CaptureJob job)
        => RunAsync(engine, job, null).GetAwaiter().GetResult();

    /// <summary>
    /// The engine is only touched on the calling thread. Between two frames <paramref name="keepGoing"/> gets the number of saved
    /// pictures; it lets the caller handle input and drawing, and answers false to stop. Without it the run completes synchronously.
    /// </summary>
    public static async Task<CaptureRunResult> RunAsync(IMediaEngine engine, CaptureJob job, Func<int, ValueTask<bool>>? keepGoing)
    {
        var requested = ClampCount(job.Count);
        var interval = ClampInterval(job.IntervalFrames);
        var files = new List<string>(requested);

        if (!engine.IsOpen)
        {
            return new CaptureRunResult(
                requested, 0, false, engine.IsPaused, false,
                CaptureBannerKind.Failure, UiCopy.CaptureNoMedia, files);
        }

        engine.Pause();

        var folderCheck = PathValidator.ValidateLocalFilePath(job.FolderPath);
        if (!folderCheck.Success || folderCheck.FullPath is null)
        {
            return new CaptureRunResult(
                requested, 0, false, true, false,
                CaptureBannerKind.Failure, folderCheck.Error ?? UiCopy.CaptureSaveFailed, files);
        }

        try
        {
            Directory.CreateDirectory(folderCheck.FullPath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return new CaptureRunResult(
                requested, 0, false, true, false,
                CaptureBannerKind.Failure, UiCopy.CaptureSaveFailed, files);
        }

        var start = TimeSpan.FromSeconds(Math.Max(0, engine.Position));
        var hitEnd = engine.Duration > 0 && engine.Position >= engine.Duration - 0.001;

        CaptureRunResult Stopped() => new(
            requested, files.Count, false, true, false,
            CaptureBannerKind.Info, string.Format(UiCopy.CaptureCancelled, files.Count), files, Cancelled: true);
        CaptureRunResult Stalled() => new(
            requested, files.Count, false, true, false,
            CaptureBannerKind.Failure, string.Format(UiCopy.CaptureStalled, files.Count), files);

        // True once the picture is there, false when the user stopped the run, null when it did not load in time.
        async ValueTask<bool?> Arrives(Func<bool> there)
        {
            var waited = System.Diagnostics.Stopwatch.StartNew();
            while (!there())
            {
                if (keepGoing is not null && !await keepGoing(files.Count))
                {
                    return false;
                }

                if (waited.Elapsed > LoadWait)
                {
                    return null;
                }

                if (keepGoing is null)
                {
                    Thread.Sleep(5);
                }
                else
                {
                    await Task.Delay(15);
                }
            }

            return true;
        }

        var bySeconds = job.Unit == CaptureIntervalUnit.Seconds;
        if ((bySeconds || job.Streaming) && await Arrives(() => !engine.IsSeeking) is not true and var first)
        {
            return first is null ? Stalled() : Stopped();
        }

        for (var index = 1; index <= requested; index++)
        {
            // A run in seconds spreads over the video, so each name carries its own time.
            var stamp = bySeconds ? TimeSpan.FromSeconds(Math.Max(0, engine.Position)) : start;
            // The same second captured again gets a new name: an earlier picture is never written over.
            var path = ClipSave.UniquePath(Path.Combine(folderCheck.FullPath, FileName(job.Stem, stamp, index, job.Format)));
            if (!engine.ScreenshotToFile(path))
            {
                return new CaptureRunResult(
                    requested,
                    files.Count,
                    hitEnd,
                    true,
                    false,
                    CaptureBannerKind.Failure,
                    files.Count == 0
                        ? UiCopy.CaptureSaveFailed
                        : string.Format(UiCopy.CapturePartialFailBanner, files.Count, requested),
                    files);
            }

            files.Add(path);

            if (index == requested)
            {
                break;
            }

            var before = engine.Position;
            if (bySeconds)
            {
                // Counted from the first picture, so small seek errors do not add up.
                var target = start.TotalSeconds + ((double)index * interval);
                if (engine.Duration > 0 && target > engine.Duration - 0.1)
                {
                    hitEnd = true;
                    break;
                }

                if (keepGoing is not null && !await keepGoing(files.Count))
                {
                    return Stopped();
                }

                engine.Seek(target);
                // Straight after the call the engine may still show the old place and not yet say that it is seeking.
                if (await Arrives(() => Math.Abs(engine.Position - before) > 1e-3 && !engine.IsSeeking) is not true and var arrived)
                {
                    return arrived is null ? Stalled() : Stopped();
                }

                continue;
            }

            for (var step = 0; step < interval; step++)
            {
                if (keepGoing is not null && !await keepGoing(files.Count))
                {
                    return Stopped();
                }

                var from = engine.Position;
                engine.FrameStep(+1);
                // A stream that is still loading shows the old frame for a while; that is not the end of the video.
                if (job.Streaming && engine.Duration > 0 && from < engine.Duration - 1
                    && await Arrives(() => Math.Abs(engine.Position - from) > 1e-9) is not true and var stepped)
                {
                    return stepped is null ? Stalled() : Stopped();
                }
            }

            if (engine.Duration > 0 && engine.Position >= engine.Duration - 0.001)
            {
                hitEnd = true;
                if (engine.Position <= before + 1e-9)
                {
                    break;
                }

                continue;
            }

            if (engine.Position <= before + 1e-9)
            {
                hitEnd = true;
                break;
            }
        }

        if (files.Count < requested)
        {
            return new CaptureRunResult(
                requested,
                files.Count,
                true,
                true,
                false,
                files.Count == 0 ? CaptureBannerKind.Failure : CaptureBannerKind.Info,
                    files.Count == 0
                        ? UiCopy.CaptureSaveFailed
                        : EofBanner(requested, files.Count),
                    files);
        }

        return new CaptureRunResult(requested, files.Count, hitEnd, true, false, CaptureBannerKind.None, "", files);
    }

    private static bool PathsEqual(string left, string right)
    {
        try
        {
            return string.Equals(Path.GetFullPath(left), Path.GetFullPath(right), PathValidator.PathComparison);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return false;
        }
    }
}

public sealed class CaptureSheetState
{
    public bool Open { get; set; }
    public int Count { get; set; } = StillFrameCapture.DefaultCount;
    public int IntervalFrames { get; set; } = StillFrameCapture.DefaultInterval;
    /// <summary>What the user picked; it stays for the session. Until then the source decides.</summary>
    public CaptureIntervalUnit? ChosenUnit { get; set; }
    public CaptureIntervalUnit DefaultUnit { get; set; } = CaptureIntervalUnit.Frames;
    public CaptureIntervalUnit Unit => ChosenUnit ?? DefaultUnit;
    public static string SpokenName(CaptureIntervalUnit unit) => unit == CaptureIntervalUnit.Seconds ? "간격을 초로" : "간격을 프레임으로";
    public CaptureFormat Format { get; set; } = StillFrameCapture.DefaultFormat;
    public string FolderPath { get; set; } = StillFrameCapture.DefaultFolderPath();
    public bool StillFramesOnly { get; } = true;
    public bool HasQualityControls { get; } = false;

    public string FolderLabel => StillFrameCapture.FolderLabel(FolderPath);
    public string IntervalText => Unit == CaptureIntervalUnit.Seconds ? $"{IntervalFrames}초" : $"{IntervalFrames}프레임";
    public string Title => UiCopy.CaptureSheetTitle;
    public string CountLabel => UiCopy.CaptureCount;
    public string IntervalLabel => UiCopy.CaptureInterval;
    public string FormatLabel => UiCopy.CaptureFormatLabel;
    public string FolderFieldLabel => UiCopy.CaptureFolder;
    public string CountRange => UiCopy.CaptureCountRange;
    public string Footer => UiCopy.CaptureFooter;
    public string StartLabel => UiCopy.CaptureStart;
    public string CancelLabel => UiCopy.CaptureCancel;
    public string ChangeFolderLabel => UiCopy.CaptureChangeFolder;
    public string PanelColor => SkinA.Panel;
    public string StartColor => SkinA.Accent;
    public string TextColor => SkinA.Text;
    public string SecondaryColor => SkinA.Secondary;
    public int PanelRadius => SkinA.RadiusPanel;
    public int StartRadius => SkinA.RadiusControl;
    public bool NeedsConfirm => StillFrameCapture.NeedsConfirm(Count);
    public IReadOnlyList<CaptureFormat> Formats => CaptureFormats.All;

    public void NudgeCount(int delta) => Count = StillFrameCapture.ClampCount(Count + delta);

    public void NudgeInterval(int delta) => IntervalFrames = StillFrameCapture.ClampInterval(IntervalFrames + delta);
}

public sealed class CaptureBannerState
{
    public string Text { get; set; } = "";
    public CaptureBannerKind Kind { get; set; } = CaptureBannerKind.None;
    public string? FolderPath { get; set; }
    public bool Visible => !string.IsNullOrWhiteSpace(Text);
    public bool HasFolderLink => Visible && !string.IsNullOrWhiteSpace(FolderPath);

    public void Clear()
    {
        Text = "";
        Kind = CaptureBannerKind.None;
        FolderPath = null;
    }

    public void Show(CaptureBannerKind kind, string text)
    {
        FolderPath = null;
        Kind = string.IsNullOrWhiteSpace(text) ? CaptureBannerKind.None : kind;
        Text = string.IsNullOrWhiteSpace(text) ? "" : text.Trim();
    }
}
