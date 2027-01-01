using System.Globalization;
using System.Text.RegularExpressions;
using VideoPlayer.Core.Safety;
using VideoPlayer.Core.Shell;

namespace VideoPlayer.Core.Clip;

public enum ClipFormat
{
    StreamCopy,
    Webp,
    Gif,
    Exact
}

public enum ClipBannerKind
{
    None,
    Info,
    Failure
}

public enum ClipTickKind
{
    Square
}

public enum ClipHandle
{
    Start,
    End
}

public static class ClipFormats
{
    public static IReadOnlyList<ClipFormat> All { get; } =
        [ClipFormat.StreamCopy, ClipFormat.Exact, ClipFormat.Webp, ClipFormat.Gif];

    public static string Label(ClipFormat format)
        => format switch
        {
            ClipFormat.Webp => UiCopy.ClipFormatWebp,
            ClipFormat.Gif => UiCopy.ClipFormatGif,
            ClipFormat.Exact => UiCopy.ClipFormatExact,
            _ => UiCopy.ClipFormatStreamCopy
        };

    public static string SpokenName(ClipFormat format)
        => format == ClipFormat.Exact ? "정확히 자르기 형식" : $"{Label(format)} 형식";

    public static string Extension(ClipFormat format, string? sourcePath)
        => format switch
        {
            ClipFormat.Webp => "webp",
            ClipFormat.Gif => "gif",
            ClipFormat.Exact => "mp4",
            _ => SourceExtension(sourcePath)
        };

    public static string SourceExtension(string? sourcePath)
    {
        var ext = Path.GetExtension(sourcePath);
        if (string.IsNullOrWhiteSpace(ext))
        {
            return "mkv";
        }

        return ext.TrimStart('.').ToLowerInvariant();
    }

    public static ClipFormat Parse(string? value)
    {
        if (string.Equals(value, "webp", StringComparison.OrdinalIgnoreCase))
        {
            return ClipFormat.Webp;
        }

        if (string.Equals(value, "gif", StringComparison.OrdinalIgnoreCase))
        {
            return ClipFormat.Gif;
        }

        if (string.Equals(value, "exact", StringComparison.OrdinalIgnoreCase))
        {
            return ClipFormat.Exact;
        }

        return ClipFormat.StreamCopy;
    }

    /// <summary>webp and gif re-encode with fps + ping-pong. Only 원본복사 locks those controls.</summary>
    public static bool EncodingEnabled(ClipFormat format)
        => format is ClipFormat.Webp or ClipFormat.Gif;

    public static bool PaletteNoticeVisible(ClipFormat format)
        => format == ClipFormat.Gif;

    public static bool KeyframeNoticeVisible(ClipFormat format)
        => format == ClipFormat.StreamCopy;

    public static bool ExactNoticeVisible(ClipFormat format)
        => format == ClipFormat.Exact;
}

public sealed record ClipJob(
    string SourcePath,
    string Stem,
    string FolderPath,
    double StartSeconds,
    double EndSeconds,
    ClipFormat Format,
    int? Fps,
    bool PingPong,
    int AudioIndex = 0);

public sealed record ClipRunResult(
    bool Saved,
    string? Path,
    ClipBannerKind BannerKind,
    string Banner,
    bool SheetStaysOpen,
    IReadOnlyList<string> Arguments,
    double? ActualSeconds = null);

public readonly record struct ClipProcessResult(bool Success, int ExitCode, string Error);

public interface IClipProcessRunner
{
    string? Executable { get; }

    ClipProcessResult Run(string executable, IReadOnlyList<string> arguments);
}

/// <summary>
/// Confirmed v4 구간 저장. Stream-copy, animated webp, or 256-color gif.
/// Folder is clip-only (default Videos\구간), never the capture folder.
/// CPO: while the sheet is open, start/end handles sit on the seek bar (no I/O letters).
/// Default range is playhead at sheet-open → media end. Export that range only.
/// Handle drag is allowed; dragging empty seek to create a range is not.
/// </summary>
public static partial class ClipSave
{
    public const double MinDurationSeconds = 1;
    public const int MinFps = 1;
    public const int MaxFps = 60;
    public const int NudgeFromSourceFps = 15;
    public const int GifPaletteColors = 256;
    public const int WebpQuality = 80;

    /// <summary>Rounds each side of the picture down to an even number; yuv420p cannot hold an odd width or height.</summary>
    public const string EvenSizeFilter = "scale=trunc(iw/2)*2:trunc(ih/2)*2";
    /// <summary>The names Korean Windows shows for the folder; on the disk it is Videos\구간.</summary>
    public const string DefaultFolderLabel = @"동영상\구간";
    public const string DefaultFolderLeaf = "구간";
    public const ClipFormat DefaultFormat = ClipFormat.StreamCopy;
    public const bool DefaultPingPong = false;
    public const ClipTickKind TickKind = ClipTickKind.Square;
    public const int TickSizePx = SkinA.IoTickSizePx;
    public const bool RenderIoLetters = false;
    public const bool HasPaletteControl = false;
    public const bool HasRecordButton = false;
    public const bool HasVideoDragSelect = false;
    public const bool HasSheetCurrentMarks = true;
    public const bool HasKeyboardIoMarks = true;
    public const bool HasSheetRangeHandles = true;
    public const bool HasEmptySeekRangeDrag = false;
    public const int HandleSizePx = 8;
    public const double SeekMarkPadPx = 7;

    public static bool IsLongEnough(double durationSeconds)
        => durationSeconds >= MinDurationSeconds - 1e-9;

    public static bool IsValidRange(double start, double end)
        => end >= start && IsLongEnough(end - start);

    public static bool CanSave(bool hasMedia, double start, double end)
        => hasMedia && IsValidRange(start, end);

    public static bool EncodingEnabled(ClipFormat format) => ClipFormats.EncodingEnabled(format);

    public static int? EffectiveFps(ClipFormat format, int? fps)
        => EncodingEnabled(format) ? ClampFps(fps) : null;

    public static bool EffectivePingPong(ClipFormat format, bool pingPong)
        => EncodingEnabled(format) && pingPong;

    public static int? ClampFps(int? fps)
    {
        if (fps is null)
        {
            return null;
        }

        return Math.Clamp(fps.Value, MinFps, MaxFps);
    }

    public static int? NudgeFps(int? current, int delta)
    {
        if (current is null)
        {
            return delta > 0 ? NudgeFromSourceFps : null;
        }

        var next = current.Value + delta;
        if (next < MinFps)
        {
            return null;
        }

        return Math.Clamp(next, MinFps, MaxFps);
    }

    public static (double Start, double End) ResolveRange(
        double? inMark,
        double? outMark,
        double position,
        double mediaDuration)
    {
        double start;
        double end;
        if (inMark is { } inn && outMark is { } outt)
        {
            start = inn;
            end = outt;
        }
        else if (inMark is { } onlyIn)
        {
            start = onlyIn;
            end = mediaDuration > 0 ? mediaDuration : onlyIn;
        }
        else if (outMark is { } onlyOut)
        {
            start = 0;
            end = onlyOut;
        }
        else
        {
            start = Math.Max(0, position);
            end = mediaDuration > 0 ? mediaDuration : start;
        }

        if (double.IsNaN(start) || start < 0)
        {
            start = 0;
        }

        if (double.IsNaN(end) || end < 0)
        {
            end = 0;
        }

        if (mediaDuration > 0)
        {
            start = Math.Clamp(start, 0, mediaDuration);
            end = Math.Clamp(end, 0, mediaDuration);
        }

        return (start, end);
    }

    public static (double Start, double End) SheetOpenRange(
        double? inMark,
        double? outMark,
        double position,
        double mediaDuration)
    {
        var playhead = ClampMark(position, mediaDuration);
        var mediaEnd = mediaDuration > 0 ? mediaDuration : playhead;
        var start = inMark is { } inn ? ClampMark(inn, mediaDuration) : playhead;
        var end = outMark is { } outt ? ClampMark(outt, mediaDuration) : mediaEnd;
        return (start, end);
    }

    public static double ClampMark(double seconds, double mediaDuration)
    {
        if (double.IsNaN(seconds) || seconds < 0)
        {
            seconds = 0;
        }

        if (mediaDuration > 0)
        {
            return Math.Clamp(seconds, 0, mediaDuration);
        }

        return seconds;
    }

    public static double HandleLeft(double ratio, double hostWidth, double handleWidth)
    {
        var span = Math.Max(0, hostWidth - (SeekMarkPadPx * 2) - handleWidth);
        return SeekMarkPadPx + (span * Math.Clamp(ratio, 0, 1));
    }

    public static double TimeFromSeekX(double x, double hostWidth, double handleWidth, double mediaDuration)
    {
        var span = Math.Max(0, hostWidth - (SeekMarkPadPx * 2) - handleWidth);
        if (span <= 0 || mediaDuration <= 0)
        {
            return 0;
        }

        var ratio = Math.Clamp((x - SeekMarkPadPx - (handleWidth / 2)) / span, 0, 1);
        return ratio * mediaDuration;
    }

    public static double TickRatio(double? mark, double mediaDuration)
    {
        if (mark is not { } value || mediaDuration <= 0)
        {
            return 0;
        }

        return Math.Clamp(value / mediaDuration, 0, 1);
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
        var cleaned = FileNameSanitizer.ForDisplay(string.IsNullOrWhiteSpace(stem) ? "clip" : stem);
        if (cleaned is "(이름 없음)" or "clip")
        {
            return "clip";
        }

        return cleaned.TrimEnd('…').Trim();
    }

    public static string FileName(
        string? stem,
        double startSeconds,
        double endSeconds,
        ClipFormat format,
        string? sourcePath)
    {
        var safe = SanitizeStem(stem);
        var start = Clock(TimeSpan.FromSeconds(Math.Max(0, startSeconds)));
        var end = Clock(TimeSpan.FromSeconds(Math.Max(0, endSeconds)));
        return $"{safe}_{start}-{end}.{ClipFormats.Extension(format, sourcePath)}";
    }

    public static string DefaultFolderPath()
    {
        var videos = Environment.GetFolderPath(Environment.SpecialFolder.MyVideos);
        if (string.IsNullOrWhiteSpace(videos)
            || PathsEqual(videos, Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)))
        {
            var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            videos = string.IsNullOrWhiteSpace(home) ? "Videos" : Path.Combine(home, "Videos");
        }

        return Path.Combine(videos, DefaultFolderLeaf);
    }

    public static string ResolveFolder(string? lastUsed)
    {
        if (string.IsNullOrWhiteSpace(lastUsed))
        {
            return DefaultFolderPath();
        }

        var check = PathValidator.ValidateLocalFilePath(lastUsed);
        if (!check.Success || check.FullPath is null)
        {
            return DefaultFolderPath();
        }

        if (!Directory.Exists(check.FullPath) && !PathsEqual(check.FullPath, DefaultFolderPath()))
        {
            return DefaultFolderPath();
        }

        return check.FullPath;
    }

    public static bool TryAcceptFolder(string? path, out string fullPath)
    {
        var check = PathValidator.ValidateLocalFilePath(path);
        if (!check.Success || check.FullPath is null)
        {
            fullPath = DefaultFolderPath();
            return false;
        }

        fullPath = check.FullPath;
        return true;
    }

    public static string FolderLabel(string? folderPath)
    {
        if (string.IsNullOrWhiteSpace(folderPath) || PathsEqual(folderPath, DefaultFolderPath()))
        {
            return DefaultFolderLabel;
        }

        var trimmed = folderPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var leaf = Path.GetFileName(trimmed);
        var parent = Path.GetFileName(Path.GetDirectoryName(trimmed) ?? "");
        if (string.Equals(leaf, DefaultFolderLeaf, PathValidator.PathComparison)
            && (string.Equals(parent, "Videos", PathValidator.PathComparison)
                || string.Equals(parent, "videos", StringComparison.OrdinalIgnoreCase)))
        {
            return DefaultFolderLabel;
        }

        return string.IsNullOrWhiteSpace(leaf) ? DefaultFolderLabel : leaf;
    }

    public static string Timestamp(double seconds)
        => Math.Max(0, seconds).ToString("0.###", CultureInfo.InvariantCulture);

    public static string? VideoFilter(ClipJob job)
    {
        if (!EncodingEnabled(job.Format))
        {
            return null;
        }

        var fps = EffectiveFps(job.Format, job.Fps);
        var pingPong = EffectivePingPong(job.Format, job.PingPong);
        var parts = new List<string>();
        if (fps is { } rate)
        {
            parts.Add($"fps={rate.ToString(CultureInfo.InvariantCulture)}");
        }

        if (pingPong)
        {
            parts.Add("split[fwd][tmp];[tmp]reverse[rev];[fwd][rev]concat=n=2:v=1:a=0");
        }

        if (job.Format == ClipFormat.Gif)
        {
            parts.Add($"split[s0][s1];[s0]palettegen=max_colors={GifPaletteColors}[p];[s1][p]paletteuse");
        }

        return parts.Count == 0 ? null : string.Join(',', parts);
    }

    public static IReadOnlyList<string> BuildArguments(ClipJob job, string outputPath)
    {
        var start = Math.Max(0, job.StartSeconds);
        var duration = Math.Max(0, job.EndSeconds - start);
        var args = new List<string> { "-y", "-ss", Timestamp(start) };
        if (EncodingEnabled(job.Format))
        {
            // The length limits what is read: reverse and palettegen wait for the end of their input, and the round trip is twice as long as the range.
            args.AddRange(["-t", Timestamp(duration), "-i", job.SourcePath]);
        }
        else
        {
            args.AddRange(["-i", job.SourcePath, "-t", Timestamp(duration)]);
        }

        if (job.Format == ClipFormat.StreamCopy)
        {
            // Phones and cameras add data tracks (timecode, motion) that no container takes back, and one of them made the whole copy fail.
            args.AddRange(["-c", "copy", "-map", "0", "-dn", "-ignore_unknown", "-avoid_negative_ts", "make_zero", outputPath]);
            return args;
        }

        if (job.Format == ClipFormat.Exact)
        {
            // Decoding from the keyframe before the start and cutting on the frame makes the file begin and end where it was asked to; audio is kept.
            // libx264 with yuv420p refuses an odd width or height (a 1919x1080 source), so each side is rounded down to an even number.
            // An mp4 plays its first sound track, so it gets the one that is being listened to.
            args.AddRange(["-map", "0:v:0", "-map", $"0:a:{job.AudioIndex.ToString(CultureInfo.InvariantCulture)}?", "-vf", EvenSizeFilter, "-c:v", "libx264", "-preset", "veryfast", "-crf", "20", "-pix_fmt", "yuv420p", "-c:a", "aac", "-b:a", "192k", "-movflags", "+faststart", outputPath]);
            return args;
        }

        args.Add("-an");
        var filter = VideoFilter(job);
        if (filter is not null)
        {
            args.AddRange(["-vf", filter]);
        }

        if (job.Format == ClipFormat.Webp)
        {
            args.AddRange(["-loop", "0", "-c:v", "libwebp", "-quality", WebpQuality.ToString(CultureInfo.InvariantCulture)]);
        }

        args.Add(outputPath);
        return args;
    }

    public static ClipRunResult Run(ClipJob job, IClipProcessRunner runner)
    {
        if (string.IsNullOrWhiteSpace(job.SourcePath) || !File.Exists(job.SourcePath))
        {
            return Fail(UiCopy.ClipNoMedia, Array.Empty<string>());
        }

        if (!IsValidRange(job.StartSeconds, job.EndSeconds))
        {
            return Fail(UiCopy.ClipTooShort, Array.Empty<string>());
        }

        var folderCheck = PathValidator.ValidateLocalFilePath(job.FolderPath);
        if (!folderCheck.Success || folderCheck.FullPath is null)
        {
            return Fail(folderCheck.Error ?? UiCopy.ClipSaveFailed, Array.Empty<string>());
        }

        try
        {
            Directory.CreateDirectory(folderCheck.FullPath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return Fail(UiCopy.ClipSaveFailed, Array.Empty<string>());
        }

        var output = Path.Combine(
            folderCheck.FullPath,
            FileName(job.Stem, job.StartSeconds, job.EndSeconds, job.Format, job.SourcePath));
        // Never replace a file that is already there (a copy and an exact cut of one range share a name).
        output = UniquePath(output);
        if (!PathValidator.IsInsideDirectory(output, folderCheck.FullPath))
        {
            return Fail(UiCopy.ClipSaveFailed, Array.Empty<string>());
        }

        var args = BuildArguments(job with { FolderPath = folderCheck.FullPath }, output);
        if (string.IsNullOrWhiteSpace(runner.Executable))
        {
            return Fail(UiCopy.ClipFfmpegMissing, args);
        }

        var result = runner.Run(runner.Executable, args);
        if (!result.Success)
        {
            // The name was free before ffmpeg started, so whatever sits there now is this run's unfinished file (a failed or timed-out run leaves one).
            DeleteUnfinished(output);
            return Fail(UiCopy.ClipEncodeFailed, args);
        }

        double? actual = null;
        if (job.Format == ClipFormat.StreamCopy)
        {
            // Opening the file with no output makes ffmpeg exit non-zero but still print its length.
            actual = ParseOutputSeconds(runner.Run(runner.Executable, ["-hide_banner", "-i", output]).Error);
        }

        return new ClipRunResult(true, output, ClipBannerKind.None, "", false, args, actual);
    }

    public static string UniquePath(string path)
    {
        if (!File.Exists(path))
        {
            return path;
        }

        var folder = Path.GetDirectoryName(path) ?? "";
        var stem = Path.GetFileNameWithoutExtension(path);
        var extension = Path.GetExtension(path);
        for (var n = 2; n < 1000; n++)
        {
            var candidate = Path.Combine(folder, $"{stem} ({n}){extension}");
            if (!File.Exists(candidate))
            {
                return candidate;
            }
        }

        // 998 copies already sit there: a random suffix still keeps the promise never to write over a file (ffmpeg runs with -y).
        string unique;
        do
        {
            unique = Path.Combine(folder, $"{stem} ({Guid.NewGuid():N}){extension}");
        }
        while (File.Exists(unique));

        return unique;
    }

    private static void DeleteUnfinished(string output)
    {
        try
        {
            File.Delete(output);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Nothing more to do: the failure banner is already what the person sees.
        }
    }

    /// <summary>The `Duration: HH:MM:SS.xx` line ffmpeg prints when it opens the written file is its real length (the closing `time=` statistics leave out the lead-in before the keyframe).</summary>
    public static double? ParseOutputSeconds(string? stderr)
    {
        if (string.IsNullOrEmpty(stderr))
        {
            return null;
        }

        var match = OutputTimeRegex().Match(stderr);
        if (!match.Success)
        {
            return null;
        }

        return int.Parse(match.Groups["h"].Value, CultureInfo.InvariantCulture) * 3600
            + int.Parse(match.Groups["m"].Value, CultureInfo.InvariantCulture) * 60
            + double.Parse(match.Groups["s"].Value, CultureInfo.InvariantCulture);
    }

    [GeneratedRegex(@"Duration: (?<h>[0-9]{2,}):(?<m>[0-9]{2}):(?<s>[0-9]{2}(?:\.[0-9]+)?)")]
    private static partial Regex OutputTimeRegex();

    private static ClipRunResult Fail(string banner, IReadOnlyList<string> arguments)
        => new(false, null, ClipBannerKind.Failure, banner, true, arguments);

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

public sealed class ClipSheetState
{
    public bool Open { get; set; }
    public ClipFormat Format { get; set; } = ClipSave.DefaultFormat;
    public int? Fps { get; set; }
    public bool PingPong { get; set; } = ClipSave.DefaultPingPong;
    public string FolderPath { get; set; } = ClipSave.DefaultFolderPath();
    public string Stem { get; set; } = "";
    public string SourcePath { get; set; } = "";
    public double? InMark { get; set; }
    public double? OutMark { get; set; }
    public double StartSeconds { get; set; }
    public double EndSeconds { get; set; }
    public double ClipDurationSeconds { get; set; }
    public bool CanSave { get; set; }
    public bool HasMedia { get; set; }

    public bool FpsEnabled => ClipSave.EncodingEnabled(Format);
    public bool PingPongEnabled => ClipSave.EncodingEnabled(Format);
    public bool PingPongOn => ClipSave.EffectivePingPong(Format, PingPong);
    public bool PaletteNoticeVisible => ClipFormats.PaletteNoticeVisible(Format);
    public bool KeyframeNoticeVisible => ClipFormats.KeyframeNoticeVisible(Format);
    public bool ExactNoticeVisible => ClipFormats.ExactNoticeVisible(Format);
    public bool EncodingLockHintVisible => !ClipSave.EncodingEnabled(Format);
    public bool HasPaletteControl { get; } = ClipSave.HasPaletteControl;
    public bool HasRecordButton { get; } = ClipSave.HasRecordButton;
    public bool HasVideoDragSelect { get; } = ClipSave.HasVideoDragSelect;
    public bool HasSheetCurrentMarks { get; } = ClipSave.HasSheetCurrentMarks;
    public bool HasKeyboardIoMarks { get; } = ClipSave.HasKeyboardIoMarks;
    public bool CanMarkCurrent => HasMedia;
    public bool HasSheetRangeHandles { get; } = ClipSave.HasSheetRangeHandles;
    public bool HasEmptySeekRangeDrag { get; } = ClipSave.HasEmptySeekRangeDrag;
    public int HandleSizePx { get; } = ClipSave.HandleSizePx;
    public bool ShowStartHandle => Open && HasMedia && InMark is not null;
    public bool ShowEndHandle => Open && HasMedia && OutMark is not null;
    public string StartHandleLetter => "";
    public string EndHandleLetter => "";
    public bool RenderIoLetters { get; } = ClipSave.RenderIoLetters;
    public ClipTickKind TickKind { get; } = ClipSave.TickKind;
    public int TickSizePx { get; } = ClipSave.TickSizePx;
    public string InLetter => "";
    public string OutLetter => "";
    public string TickColor => SeriesOn.Accent;
    public bool ShowInTick => InMark is not null;
    public bool ShowOutTick => OutMark is not null;
    public IReadOnlyList<ClipFormat> Formats => ClipFormats.All;

    public string Title => UiCopy.ClipSave;
    public string StartLabel => UiCopy.ClipStart;
    public string EndLabel => UiCopy.ClipEnd;
    public string SetFromNowLabel => UiCopy.ClipSetFromNow;
    public string DurationLabel => UiCopy.ClipDuration;
    public string FormatLabel => UiCopy.ClipFormat;
    public string FpsLabel => UiCopy.ClipFps;
    public string PingPongLabel => UiCopy.ClipPingPong;
    public string PingPongValue => PingPongOn ? "켬" : "끔";
    public string PingPongSpokenName => $"{PingPongLabel} {PingPongValue}";
    public string PaletteLabel => UiCopy.ClipPalette;
    public string PaletteValue => UiCopy.ClipPaletteValue;
    public string EncodingLockHint => UiCopy.ClipEncodingOff;
    public string KeyframeNotice => UiCopy.ClipKeyframeNotice;
    public string ExactNotice => UiCopy.ClipExactNotice;
    public string FolderFieldLabel => UiCopy.ClipFolder;
    public string FileFieldLabel => UiCopy.ClipFile;
    public string ChangeFolderLabel => UiCopy.ClipChangeFolder;
    public string SaveLabel => UiCopy.ClipSaveAction;
    public string CancelLabel => UiCopy.ClipCancel;
    public string FolderLabel => ClipSave.FolderLabel(FolderPath);
    public string StartText => TransportState.Format(StartSeconds);
    public string EndText => TransportState.Format(EndSeconds);
    public string DurationText => TransportState.Format(ClipDurationSeconds);
    public string FpsText => Fps is { } fps
        ? fps.ToString(CultureInfo.InvariantCulture)
        : UiCopy.ClipFpsSource;
    public string PreviewFileName => ClipSave.FileName(Stem, StartSeconds, EndSeconds, Format, SourcePath);
    public string PanelColor => SkinA.Panel;
    public string SaveColor => SkinA.Accent;
    public string TextColor => SkinA.Text;
    public string SecondaryColor => SkinA.Secondary;
    public int PanelRadius => SkinA.RadiusPanel;
    public int SaveRadius => SkinA.RadiusControl;
    public int TitleSize => SkinA.TitleSize;
    public int BodySize => SkinA.BodySize;
    public int MetaSize => SkinA.MetaSize;

    // The sheet fills in a mark that is missing. While nobody changes it, it is not the viewer's: it goes when the sheet is closed
    // without saving, or 구간 반복 (L) would repeat a part nobody chose.
    private bool _inFilled;
    private bool _outFilled;

    public void SetInMark(double seconds)
    {
        InMark = seconds;
        _inFilled = false;
    }

    public void SetOutMark(double seconds)
    {
        OutMark = seconds;
        _outFilled = false;
    }

    public void FillMissingMarks(double start, double end)
    {
        _inFilled = InMark is null;
        _outFilled = OutMark is null;
        InMark = start;
        OutMark = end;
    }

    /// <summary>A mark is there only because the open sheet needed one.</summary>
    public bool HasFilledMarks => _inFilled || _outFilled;

    /// <summary>A save of the part was started, so it was chosen: it stays when the sheet closes and for the next format.</summary>
    public void KeepFilledMarks() => _inFilled = _outFilled = false;

    public void DropFilledMarks()
    {
        InMark = _inFilled ? null : InMark;
        OutMark = _outFilled ? null : OutMark;
        KeepFilledMarks();
    }

    public void ClearMarks()
    {
        InMark = null;
        OutMark = null;
        KeepFilledMarks();
    }

    public void NudgeFps(int delta) => Fps = ClipSave.NudgeFps(Fps, delta);
}

public sealed class ClipBannerState
{
    public string Text { get; set; } = "";
    public ClipBannerKind Kind { get; set; } = ClipBannerKind.None;
    public string? FolderPath { get; set; }
    public bool Visible => !string.IsNullOrWhiteSpace(Text);
    public bool HasFolderLink => Visible && !string.IsNullOrWhiteSpace(FolderPath);

    public void Clear()
    {
        Text = "";
        Kind = ClipBannerKind.None;
        FolderPath = null;
    }

    public void Show(ClipBannerKind kind, string text)
    {
        FolderPath = null;
        Kind = string.IsNullOrWhiteSpace(text) ? ClipBannerKind.None : kind;
        Text = string.IsNullOrWhiteSpace(text) ? "" : text.Trim();
    }
}
