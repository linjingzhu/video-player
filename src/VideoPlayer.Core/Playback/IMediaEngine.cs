using VideoPlayer.Core.Shell;

namespace VideoPlayer.Core.Playback;

public sealed record MediaChapter(string Title, double Start, double End);

public interface IMediaEngine
{
    bool IsOpen { get; }
    bool IsPaused { get; }
    double Position { get; }
    double Duration { get; }
    double Volume { get; set; }
    double Speed { get; set; }
    string? VideoCodec { get; }
    string? AudioCodec { get; }
    bool HardwareActive { get; }
    string? LastError { get; }
    string? MediaTitle { get; }
    bool YouTubeLoadFailed { get; }
    IReadOnlyList<MediaChapter> Chapters { get; }
    IReadOnlyList<MediaSubtitleTrack> SubtitleTracks { get; }
    IReadOnlyList<MediaAudioTrack> AudioTracks { get; }
    int? SelectedAudioTrack { get; }
    HdrMode HdrMode { get; }
    /// <summary>Shows this subtitle file in one of the two places; null empties the place.</summary>
    bool SelectSubtitleFile(string? path, bool secondary = false);

    OpenMediaResult Open(string path, bool preferHardware, string? ytdlpPath = null);
    void Pump();
    void Play();
    void Pause();
    void Stop();
    void Seek(double seconds);
    /// <summary>A seek is under way: the picture is not yet the one at the new place.</summary>
    bool IsSeeking { get; }
    /// <summary>The last frame there is has been shown. It can come before <see cref="Duration"/> when the file or stream is cut off.</summary>
    bool HasEnded { get; }
    /// <summary>Steps one frame. Returns once the new frame is showing, so <see cref="Position"/> has moved (it does not at the first or last frame). Continuous capture relies on this to tell the end of the video from a step still under way.</summary>
    void FrameStep(int direction);
    /// <param name="withSubtitles">Draws the subtitles that are showing into the picture.</param>
    bool ScreenshotToFile(string path, bool withSubtitles = false);
    void SetFitMode(string mode);
    void SetVideoRotation(int degrees);
    void SetHdrMode(HdrMode mode);
    /// <summary>Plays this sound track. The next video starts with its own default, or with the same language when it has one.</summary>
    bool SelectAudioTrack(int id);
    void Close();

    event EventHandler<PlaybackFault>? PlaybackFaulted;
}

public sealed record PlaybackFault(
    bool Fatal,
    bool HardwareActive,
    string? Status,
    string? VideoCodec,
    string? AudioCodec);

public sealed class FakeMediaEngine : IMediaEngine
{
    public bool IsOpen { get; private set; }
    public bool IsPaused { get; private set; } = true;
    public double Position { get; private set; }
    public double Duration { get; set; } = 100;
    public double Volume { get; set; } = 1;
    public double Speed { get; set; } = 1;
    public string? VideoCodec { get; set; } = "h264";
    public string? AudioCodec { get; set; } = "aac";
    public bool HardwareActive { get; set; } = true;
    public bool FailHardware { get; set; }
    public bool FailOpen { get; set; }
    public string? ForcedUnsupportedCodec { get; set; }
    public string? LastError { get; private set; }
    public string? MediaTitle { get; set; }
    public bool YouTubeLoadFailed { get; private set; }
    public string? LastYtDlpPath { get; private set; }
    public bool ReportYouTubeFailureOnPump { get; set; }
    public int OpenCallCount { get; private set; }
    public List<MediaChapter> Chapters { get; set; } = [];
    IReadOnlyList<MediaChapter> IMediaEngine.Chapters => Chapters;
    public IReadOnlyList<MediaSubtitleTrack> SubtitleTracks { get; set; } = [];
    public IReadOnlyList<MediaAudioTrack> AudioTracks { get; set; } = [];
    public int? SelectedAudioTrack { get; private set; }
    public string? SelectedSubtitlePath { get; private set; }

    public bool SelectSubtitleFile(string? path, bool secondary = false)
    {
        if (!IsOpen)
        {
            return false;
        }

        if (!secondary)
        {
            SelectedSubtitlePath = path;
        }

        return true;
    }

    public bool SelectAudioTrack(int id)
    {
        if (!IsOpen || AudioTracks.All(track => track.Id != id))
        {
            return false;
        }

        SelectedAudioTrack = id;
        return true;
    }

    public HdrMode HdrMode { get; private set; } = HdrPassThrough.Default;

    public OpenMediaResult Open(string path, bool preferHardware, string? ytdlpPath = null)
    {
        OpenCallCount++;
        LastYtDlpPath = ytdlpPath;
        YouTubeLoadFailed = false;
        MediaTitle = null;
        if (FailOpen)
        {
            LastError = "열 수 없습니다.";
            IsOpen = false;
            return new OpenMediaResult
            {
                Success = false,
                Path = path,
                Error = LastError,
                Status = LastError
            };
        }

        if (ForcedUnsupportedCodec is not null)
        {
            IsOpen = false;
            return OpenMediaResult.Unsupported(path, ForcedUnsupportedCodec);
        }

        IsOpen = true;
        IsPaused = false;
        Position = 0;
        HardwareActive = preferHardware && !FailHardware;
        LastError = HardwareActive || !preferHardware ? null : "하드웨어 가속에 실패하여 소프트웨어로 재생합니다.";
        return new OpenMediaResult
        {
            Success = true,
            Path = path,
            VideoCodec = VideoCodec,
            AudioCodec = AudioCodec,
            HardwareActive = HardwareActive,
            AddedToRecent = true,
            Status = StatusText.Format(
                HardwareActive ? DecodePath.Hardware : DecodePath.Software,
                VideoCodec,
                AudioCodec)
        };
    }

    public void Play() => IsPaused = false;

    public void Pause() => IsPaused = true;

    public void Stop()
    {
        IsPaused = true;
        Position = 0;
    }

    public void Seek(double seconds)
    {
        Position = Math.Max(0, seconds);
        _seekPollsLeft = SeekPolls;
    }

    /// <summary>How many times <see cref="IsSeeking"/> answers yes after a seek, like a stream that has to load.</summary>
    public int SeekPolls { get; set; }
    private int _seekPollsLeft;
    public bool IsSeeking => _seekPollsLeft > 0 && _seekPollsLeft-- > 0;

    /// <summary>The file or stream stops here although <see cref="Duration"/> says it is longer.</summary>
    public bool CutOff { get; set; }
    public bool HasEnded => IsOpen && (CutOff || (Duration > 0 && Position >= Duration - 0.25));

    public double FrameDuration { get; set; } = 1d / 24d;
    public bool FailScreenshot { get; set; }
    public List<string> CapturedPaths { get; } = [];
    public bool LastScreenshotHadSubtitles { get; private set; }

    public void FrameStep(int direction)
    {
        IsPaused = true;
        var delta = direction >= 0 ? FrameDuration : -FrameDuration;
        var next = Position + delta;
        if (Duration > 0)
        {
            next = Math.Min(Duration, next);
        }

        Position = Math.Max(0, next);
    }

    public bool ScreenshotToFile(string path, bool withSubtitles = false)
    {
        if (!IsOpen || FailScreenshot || string.IsNullOrWhiteSpace(path))
        {
            return false;
        }

        try
        {
            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllBytes(path, [0x01, 0x02, 0x03]);
            CapturedPaths.Add(path);
            LastScreenshotHadSubtitles = withSubtitles;
            return File.Exists(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return false;
        }
    }

    public string AppliedFitMode { get; private set; } = "contain";

    public void SetFitMode(string mode) => AppliedFitMode = string.IsNullOrWhiteSpace(mode) ? "contain" : mode;

    public int AppliedRotation { get; private set; }

    public void SetVideoRotation(int degrees) => AppliedRotation = VideoRotation.Normalize(degrees);

    public void SetHdrMode(HdrMode mode) => HdrMode = HdrPassThrough.Clamp(mode);

    public void Pump()
    {
        if (ReportYouTubeFailureOnPump && IsOpen && LastYtDlpPath is not null)
        {
            IsOpen = false;
            YouTubeLoadFailed = true;
            LastError = UiCopy.YouTubeLoadFailed;
            ReportYouTubeFailureOnPump = false;
        }
    }

    public void Close()
    {
        IsOpen = false;
        IsPaused = true;
        Position = 0;
    }

    public event EventHandler<PlaybackFault>? PlaybackFaulted;

    public void RaisePlaybackFault(PlaybackFault fault)
        => PlaybackFaulted?.Invoke(this, fault);
}
