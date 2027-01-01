using System.Globalization;
using System.IO;
using System.Windows.Forms;
using VideoPlayer.Core.Media;
using VideoPlayer.Core.Playback;
using VideoPlayer.Core.Shell;
using Path = System.IO.Path;

namespace VideoPlayer.App.Playback;

public sealed class MpvMediaEngine : IMediaEngine, IDisposable
{
    private const ulong HwdecReply = 1;
    private const ulong TitleReply = 2;
    private const ulong SizeReply = 3;
    // The turn left for the video output to make: dwidth and dheight do not have it yet, whether it comes from the R key or the file.
    private const string OutputRotation = "video-out-params/rotate";
    private const string SoftwareFallbackError = "하드웨어 가속에 실패하여 소프트웨어로 재생합니다.";
    // mpv sub-margin-y: how far text subtitles sit above the bottom edge (default 22); raised so the floating controller does not cover them.
    private const string SubtitleMarginY = "70";
    // mpv secondary-sub-pos: how far down the lower end of the second subtitle stands, in percent of the way to the first one. At 0 (mpv's
    // default) it touches the upper edge, behind the title bar that shows while a window is paused; at 20 two lines fit below the bar.
    private const string SecondSubtitlePosition = "20";
    private static readonly TimeSpan FrameStepWait = TimeSpan.FromMilliseconds(400);

    private readonly SynchronizationContext? _ui = SynchronizationContext.Current;
    private readonly MpvNative.WakeupCallback _wakeup;
    private IntPtr _mpv;
    private bool _available;
    private bool _wakeupSet;
    private OpenWatchState _watch = OpenWatchState.Begin(true);
    private string? _openPath;
    private bool _httpOpen;
    private bool _youtube;
    private bool _preferHardware = true;
    private bool _opening;
    private int _watchId;
    private bool _dispatching;
    private bool _dispatchAgain;
    private bool _restoreAfterRetry;
    // Loading the file again drops the subtitle files that were added to it.
    private (string? First, string? Second) _subtitleFilesBeforeRetry;
    private double _displayWidth;
    private double _displayHeight;
    private bool _sideways;
    private readonly MediaTitleTracker _title = new();
    // A place asked for before the file was loaded (a slow address, a YouTube link): mpv refuses a seek until then.
    // Kept until the picture is there, because a step to the next decoder loads the file again and starts it from 0.
    private double? _pendingSeek;
    private readonly bool _headless;
    // The sound track picked for this video. A step to the next decoder loads the file again and would go back to the default.
    private int? _audioTrack;
    // When the last seek was sent, until mpv answers with playback-restart. eof-reached keeps its old yes for a moment after a seek.
    private long? _seekSent;
    private static readonly TimeSpan SeekAnswerWait = TimeSpan.FromSeconds(1);
    private double _desiredSpeed = PlaybackSpeed.Default;
    private bool _wantPause = true;

    /// <param name="headless">No picture and no sound, for the smoke test on a machine without a screen or a GPU.</param>
    public MpvMediaEngine(bool headless = false)
    {
        _headless = headless;
        _wakeup = OnWakeup;
        Host = new System.Windows.Forms.Panel
        {
            Dock = DockStyle.Fill,
            BackColor = System.Drawing.Color.Black
        };
        TryCreate();
    }

    public System.Windows.Forms.Panel Host { get; }
    public bool IsOpen { get; private set; }
    public bool IsPaused { get; private set; } = true;
    public double Position => ReadDouble("time-pos");
    public double Duration => ReadDouble("duration");
    public double Volume
    {
        get => ReadDouble("volume") / 100d;
        set
        {
            if (_available)
            {
                MpvNative.Set(_mpv, "volume", (Math.Clamp(value, 0, 1) * 100d).ToString("0.###", CultureInfo.InvariantCulture));
            }
        }
    }

    public double Speed
    {
        get => _available ? ReadDouble("speed") : _desiredSpeed;
        set
        {
            _desiredSpeed = PlaybackSpeed.Clamp(value);
            if (_available)
            {
                MpvNative.Set(_mpv, "speed", _desiredSpeed.ToString("0.###", CultureInfo.InvariantCulture));
            }
        }
    }

    // This libmpv reports the long description on video-codec / audio-codec
    // ("H.264 / AVC / MPEG-4 AVC / MPEG-4 part 10"). The short id is video-format
    // and audio-codec-name. Prefer those so the allowlist sees "h264", not the description.
    public string? VideoCodec => ReadCodec("video-format", "video-codec");
    public string? AudioCodec => ReadCodec("audio-codec-name", "audio-codec");
    public bool HardwareActive => !string.Equals(MpvNative.ReadString(_mpv, "hwdec-current"), "no", StringComparison.OrdinalIgnoreCase)
                                  && !string.IsNullOrEmpty(MpvNative.ReadString(_mpv, "hwdec-current"));
    public string? LastError { get; private set; }
    public string? MediaTitle => _title.Title;

    /// <summary>The size the video is meant to be shown at, with its aspect ratio and rotation applied; 0 while no video is loaded.</summary>
    public double VideoWidth => _sideways ? _displayHeight : _displayWidth;
    public double VideoHeight => _sideways ? _displayWidth : _displayHeight;
    public bool YouTubeLoadFailed { get; private set; }
    public event EventHandler<PlaybackFault>? PlaybackFaulted;
    public IReadOnlyList<MediaChapter> Chapters => ReadChapters();
    public IReadOnlyList<MediaSubtitleTrack> SubtitleTracks => ReadSubtitleTracks();
    public IReadOnlyList<MediaAudioTrack> AudioTracks => ReadAudioTracks();
    public int? SelectedAudioTrack
        => int.TryParse(MpvNative.ReadString(_mpv, "aid"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var id) ? id : null;

    /// <summary>The video output mpv started: gpu-next, or gpu when that one did not start.</summary>
    public string? VideoOutput => _available ? MpvNative.ReadString(_mpv, "current-vo") : null;
    public HdrMode HdrMode { get; private set; } = HdrPassThrough.Default;

    public OpenMediaResult Open(string path, bool preferHardware, string? ytdlpPath = null)
    {
        _title.Open();
        YouTubeLoadFailed = false;
        _youtube = false;
        if (!_available)
        {
            LastError = "재생에 필요한 libmpv-2.dll이 없습니다. 받은 압축 파일을 다시 풀어 주세요.";
            return new OpenMediaResult { Success = false, Path = path, Error = LastError, Status = LastError };
        }

        if (!string.IsNullOrWhiteSpace(ytdlpPath))
        {
            var preferVp9 = YouTubeMpvOptions.PreferVp9(GpuVideoDecoders.Av1, GpuVideoDecoders.Vp9);
            foreach (var option in YouTubeMpvOptions.For(ytdlpPath, preferVp9))
            {
                if (MpvNative.Set(_mpv, option.Name, option.Value) < 0)
                {
                    LastError = StatusText.PlaybackFailed(UiCopy.YouTubeLoadFailed);
                    YouTubeLoadFailed = true;
                    IsOpen = false;
                    IsPaused = true;
                    return new OpenMediaResult { Success = false, Path = path, Error = LastError, Status = LastError };
                }
            }

            _youtube = true;
        }

        // hwdec-current is empty until the decoder starts, so a read right
        // after loadfile is not a hardware failure.
        _watchId++;
        _seekSent = null;
        var watchId = _watchId;
        _openPath = path;
        _httpOpen = OpenUrlRules.IsAcceptedHttpUrl(path);
        _preferHardware = preferHardware;
        _watch = OpenWatchState.Begin(preferHardware, oneLoad: _youtube);
        _restoreAfterRetry = false;
        _pendingSeek = null;
        _audioTrack = null;
        // Set either way: what the video before asked for stays otherwise.
        MpvNative.Set(_mpv, "hwdec", OpenFailureWatch.FirstHwdecOption(_watch));

        BindToHost();
        var code = LoadFile(path);
        if (code < 0)
        {
            LastError = _httpOpen ? StatusText.PlaybackFailed() : "파일을 열 수 없습니다.";
            IsOpen = false;
            IsPaused = true;
            _watch = _watch with { Settled = true, Failed = true, FailureStatus = LastError };
            return new OpenMediaResult { Success = false, Path = path, Error = LastError, Status = LastError };
        }

        IsOpen = true;
        IsPaused = false;
        _wantPause = false;
        MpvNative.Set(_mpv, "pause", "no");

        _opening = true;
        _dispatching = true;
        try
        {
            var deadline = DateTime.UtcNow + OpenFailureWatch.SettleWindow;
            while (_watch.Pending && watchId == _watchId && DateTime.UtcNow < deadline)
            {
                var ev = MpvNative.WaitEvent(_mpv, 0.05);
                if (watchId != _watchId)
                {
                    break;
                }

                if (ev.Id == MpvNative.EventNone)
                {
                    continue;
                }

                Dispatch(ev);
            }
        }
        finally
        {
            _dispatching = false;
            _opening = false;
            if (_dispatchAgain && watchId == _watchId)
            {
                DrainEvents();
            }
        }

        return BuildOpenResult(path);
    }

    public void Pump()
    {
        if (_available)
        {
            DrainEvents();
        }
    }

    public void Play()
    {
        if (!_available)
        {
            return;
        }

        MpvNative.Set(_mpv, "pause", "no");
        IsPaused = false;
        _wantPause = false;
    }

    public void Pause()
    {
        if (!_available)
        {
            return;
        }

        MpvNative.Set(_mpv, "pause", "yes");
        IsPaused = true;
        _wantPause = true;
    }

    public void Stop()
    {
        Pause();
        if (IsOpen)
        {
            Seek(0);
        }
    }

    public void Seek(double seconds)
    {
        if (!_available)
        {
            return;
        }

        var loaded = !IsOpen || _watch.FileLoaded;
        if (!loaded || _pendingSeek is not null)
        {
            _pendingSeek = seconds;
        }

        if (!loaded)
        {
            return;
        }

        _seekSent = System.Diagnostics.Stopwatch.GetTimestamp();
        MpvNative.Command(_mpv, "seek", seconds.ToString("0.###", CultureInfo.InvariantCulture), "absolute");
    }

    // A stream that cannot seek never answers, so the wait has a limit.
    private bool SeekUnanswered => _seekSent is { } sent && System.Diagnostics.Stopwatch.GetElapsedTime(sent) < SeekAnswerWait;

    /// <summary>mpv has shown the last frame it has. A cut-off file or stream ends before <see cref="Duration"/>.</summary>
    public bool HasEnded => _available && IsOpen && !SeekUnanswered && !IsSeeking && MpvNative.ReadString(_mpv, "eof-reached") == "yes";

    /// <summary>mpv reports yes until the picture at the new place is showing, which for a stream includes loading it.</summary>
    public bool IsSeeking => _available && IsOpen && MpvNative.ReadString(_mpv, "seeking") == "yes";

    public void FrameStep(int direction)
    {
        if (!_available)
        {
            return;
        }

        var before = ReadDouble("time-pos");
        MpvNative.Command(_mpv, direction >= 0 ? "frame-step" : "frame-back-step");
        IsPaused = true;
        WaitForFrameToChange(before, direction);
    }

    /// <summary>
    /// mpv's frame-step returns as soon as the step is queued: the new frame, and time-pos with it, arrive a moment later.
    /// A caller that reads the position or takes a screenshot straight after (the continuous capture) would see the old frame and
    /// take it for the end of the video. So wait, a short while at most, until the position has moved. At the end of the file it
    /// never moves, hence the limit.
    /// </summary>
    private void WaitForFrameToChange(double before, int direction)
    {
        var duration = ReadDouble("duration");
        var atEdge = direction >= 0 ? duration > 0 && before >= duration - 0.001 : before <= 0.001;
        if (atEdge)
        {
            return;
        }

        var deadline = DateTime.UtcNow + FrameStepWait;
        while (DateTime.UtcNow < deadline)
        {
            if (Math.Abs(ReadDouble("time-pos") - before) > 1e-9)
            {
                return;
            }

            Thread.Sleep(2);
        }
    }

    public bool ScreenshotToFile(string path, bool withSubtitles = false)
    {
        if (!_available || !IsOpen || string.IsNullOrWhiteSpace(path))
        {
            return false;
        }

        var extension = Path.GetExtension(path).TrimStart('.').ToLowerInvariant();
        if (extension is "jpg" or "jpeg")
        {
            MpvNative.Set(_mpv, "screenshot-format", "jpg");
            MpvNative.Set(_mpv, "screenshot-jpeg-quality", "90");
        }
        else if (extension == "webp")
        {
            MpvNative.Set(_mpv, "screenshot-format", "webp");
            MpvNative.Set(_mpv, "screenshot-webp-quality", "80");
            MpvNative.Set(_mpv, "screenshot-webp-lossless", "no");
        }
        else
        {
            MpvNative.Set(_mpv, "screenshot-format", "png");
        }

        var code = MpvNative.Command(_mpv, "screenshot-to-file", path, withSubtitles ? "subtitles" : "video");
        return code >= 0 && File.Exists(path);
    }

    public void SetVideoRotation(int degrees)
    {
        if (!_available)
        {
            return;
        }

        MpvNative.Set(_mpv, "video-rotate", VideoRotation.Normalize(degrees).ToString(CultureInfo.InvariantCulture));
    }

    public void SetFitMode(string mode)
    {
        if (!_available)
        {
            return;
        }

        if (mode == "crop")
        {
            // Shorter side meets the frame, ratio kept: panscan 1 grows the picture until it covers the frame.
            MpvNative.Set(_mpv, "keepaspect", "yes");
            MpvNative.Set(_mpv, "panscan", "1.0");
        }
        else if (mode == "cover")
        {
            MpvNative.Set(_mpv, "keepaspect", "no");
            MpvNative.Set(_mpv, "panscan", "1.0");
        }
        else
        {
            MpvNative.Set(_mpv, "keepaspect", "yes");
            MpvNative.Set(_mpv, "panscan", "0.0");
        }
    }

    public bool SetVideoAspect(string value)
    {
        var aspect = value == "-1" ? "no" : value;
        return aspect is "no" or "16:9" or "4:3"
            && _available
            && MpvNative.Set(_mpv, "video-aspect-override", aspect) >= 0;
    }

    public int? SelectedSubtitleTrack(bool secondary = false)
        => int.TryParse(MpvNative.ReadString(_mpv, secondary ? "secondary-sid" : "sid"),
            NumberStyles.Integer, CultureInfo.InvariantCulture, out var id) ? id : null;

    public bool SelectSubtitleTrack(int? id, bool secondary = false)
        => _available && IsOpen && MpvNative.Set(_mpv, secondary ? "secondary-sid" : "sid",
            id?.ToString(CultureInfo.InvariantCulture) ?? "no") >= 0;

    public bool SetPrimarySubtitleVisibility(bool visible)
        => _available && MpvNative.Set(_mpv, "sub-visibility", visible ? "yes" : "no") >= 0;

    public bool SelectSubtitleFile(string? path, bool secondary = false)
    {
        if (path is null)
        {
            return SelectSubtitleTrack(null, secondary);
        }

        if (!_available || !IsOpen || !File.Exists(path))
        {
            return false;
        }

        var id = ExternalSubtitleTrackId(path);
        if (id is null)
        {
            var otherSelection = SelectedSubtitleTrack(!secondary);
            if (MpvNative.Command(_mpv, "sub-add", path, "auto") < 0)
            {
                return false;
            }
            // Loading must not change the other subtitle slot through mpv's default selection.
            if (!SelectSubtitleTrack(otherSelection, !secondary))
            {
                return false;
            }
            id = ExternalSubtitleTrackId(path);
        }
        return id is not null && SelectSubtitleTrack(id, secondary);
    }

    /// <summary>
    /// Reads a subtitle file again after it was changed. mpv does it by adding the file anew: it gets another number and is put in the first
    /// place, so both places are set again to what they showed.
    /// </summary>
    public bool ReloadSubtitleFile(string path)
    {
        if (!_available || !IsOpen || ExternalSubtitleTrackId(path) is not { } before)
        {
            return false;
        }

        var first = SelectedSubtitleTrack();
        var second = SelectedSubtitleTrack(secondary: true);
        var read = MpvNative.Command(_mpv, "sub-reload", before.ToString(CultureInfo.InvariantCulture)) >= 0;
        var now = read ? ExternalSubtitleTrackId(path) : null;
        // First the first place: as long as it has the new track, the second cannot get it.
        var set = SelectSubtitleTrack(first == before ? now : first);
        return SelectSubtitleTrack(second == before ? now : second, secondary: true) && set && now is not null;
    }

    public bool SelectAudioTrack(int id)
    {
        var known = AudioTracks;
        if (known.All(track => track.Id != id) || MpvNative.Set(_mpv, "aid", id.ToString(CultureInfo.InvariantCulture)) < 0)
        {
            return false;
        }

        _audioTrack = id;
        // The next episode starts in the same language when it has it.
        MpvNative.Set(_mpv, "alang", known.First(track => track.Id == id).Language ?? "");
        return true;
    }

    private int? ExternalSubtitleTrackId(string path)
    {
        var fullPath = Path.GetFullPath(path);
        foreach (var (id, file) in SubtitleFileTracks())
        {
            if (string.Equals(file, fullPath, StringComparison.OrdinalIgnoreCase))
            {
                return id;
            }
        }

        return null;
    }

    private string? SelectedSubtitleFile(bool secondary)
        => SelectedSubtitleTrack(secondary) is { } shown ? SubtitleFileTracks().FirstOrDefault(track => track.Id == shown).File : null;

    private IEnumerable<(int Id, string File)> SubtitleFileTracks()
    {
        _ = int.TryParse(MpvNative.ReadString(_mpv, "track-list/count"), out var count);
        for (var index = 0; index < count; index++)
        {
            if (MpvNative.ReadString(_mpv, $"track-list/{index}/type") == "sub"
                && MpvNative.ReadString(_mpv, $"track-list/{index}/external-filename") is { Length: > 0 } file
                && Path.IsPathFullyQualified(file)
                && int.TryParse(MpvNative.ReadString(_mpv, $"track-list/{index}/id"), out var id))
            {
                yield return (id, Path.GetFullPath(file));
            }
        }
    }

    public void SetHdrMode(HdrMode mode)
    {
        HdrMode = HdrPassThrough.Clamp(mode);
        if (!_available)
        {
            return;
        }

        ApplyHdrOptions(HdrMode, beforeInitialize: false);
    }

    public void Close()
    {
        _watchId++;
        _restoreAfterRetry = false;
        _pendingSeek = null;
        _watch = _watch with { Settled = true };
        if (_available)
        {
            MpvNative.Command(_mpv, "stop");
        }

        IsOpen = false;
        IsPaused = true;
        _wantPause = true;
    }

    public void Dispose()
    {
        _watchId++;
        _available = false;
        if (_mpv != IntPtr.Zero)
        {
            if (_wakeupSet)
            {
                MpvNative.SetWakeupCallback(_mpv, null);
                _wakeupSet = false;
            }

            MpvNative.mpv_destroy(_mpv);
            _mpv = IntPtr.Zero;
        }

        Host.Dispose();
    }

    private OpenMediaResult BuildOpenResult(string path)
    {
        if (_watch.Failed)
        {
            var status = string.IsNullOrWhiteSpace(_watch.FailureStatus)
                ? (_httpOpen ? StatusText.PlaybackFailed() : "파일을 열 수 없습니다.")
                : _watch.FailureStatus;
            if (_youtube)
            {
                status = StatusText.PlaybackFailed(UiCopy.YouTubeLoadFailed);
                YouTubeLoadFailed = true;
            }

            LastError = status;
            IsOpen = false;
            IsPaused = true;
            _wantPause = true;
            return new OpenMediaResult { Success = false, Path = path, Error = status, Status = status };
        }

        var hardware = _watch.HardwareActive || (_watch.Pending && _preferHardware);
        var video = VideoCodec;
        var audio = AudioCodec;
        if (!hardware && _preferHardware && !_watch.Pending)
        {
            LastError = SoftwareFallbackError;
        }

        return new OpenMediaResult
        {
            Success = true,
            Path = path,
            VideoCodec = video,
            AudioCodec = audio,
            HardwareActive = hardware,
            AddedToRecent = true,
            Status = StatusText.Format(hardware ? DecodePath.Hardware : DecodePath.Software, video, audio)
        };
    }

    private void OnWakeup(IntPtr _)
    {
        if (_ui is not null)
        {
            try
            {
                _ui.Post(static state => ((MpvMediaEngine)state!).DrainEvents(), this);
            }
            catch (InvalidOperationException)
            {
            }

            return;
        }

        try
        {
            if (Host.IsHandleCreated)
            {
                Host.BeginInvoke((Action)DrainEvents);
            }
        }
        catch (InvalidOperationException)
        {
        }
    }

    private void DrainEvents()
    {
        if (_dispatching || !_available)
        {
            _dispatchAgain = true;
            return;
        }

        _dispatching = true;
        try
        {
            do
            {
                _dispatchAgain = false;
                while (_available)
                {
                    var ev = MpvNative.WaitEvent(_mpv, 0);
                    if (ev.Id == MpvNative.EventNone)
                    {
                        break;
                    }

                    Dispatch(ev);
                }
            }
            while (_dispatchAgain && _available);
        }
        catch (Exception ex)
        {
            // A malformed libmpv event must not take down the UI thread.
            LastError = ex.Message;
        }
        finally
        {
            _dispatching = false;
        }
    }

    private void Dispatch(MpvNative.MpvEventView ev)
    {
        switch (ev.Id)
        {
            case MpvNative.EventStartFile:
                _title.FileStarted();
                break;
            case MpvNative.EventFileLoaded:
                ReapplyAfterRetry();
                Apply(new OpenSignal(OpenSignalKind.FileLoaded));
                if (_pendingSeek is { } place)
                {
                    Seek(place);
                }

                break;
            case MpvNative.EventPlaybackRestart when _watch.FileLoaded && !_watch.Failed:
                if (!IsSeeking)
                {
                    _seekSent = null;
                }

                Apply(new OpenSignal(OpenSignalKind.HwdecCurrent, HwdecCurrent: MpvNative.ReadString(_mpv, "hwdec-current")));
                if (_watch.Settled)
                {
                    // The decoder is decided, so the file is not loaded again and the seek already sent will arrive.
                    _pendingSeek = null;
                }

                break;
            case MpvNative.EventPropertyChange:
                var change = MpvNative.ReadPropertyChange(ev.Data);
                if (string.Equals(change.Name, "media-title", StringComparison.Ordinal))
                {
                    _title.Report(change.Value, _youtube ? _openPath : null);
                }
                else if (string.Equals(change.Name, "hwdec-current", StringComparison.Ordinal))
                {
                    Apply(new OpenSignal(OpenSignalKind.HwdecCurrent, HwdecCurrent: change.Value));
                }
                else if (string.Equals(change.Name, OutputRotation, StringComparison.Ordinal))
                {
                    _sideways = int.TryParse(change.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var turn) && turn % 180 != 0;
                }
                else
                {
                    // Between two videos mpv reports no size: 0, so the window is never fitted to the video before.
                    var size = double.TryParse(change.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var known) && known > 0 ? known : 0;
                    if (string.Equals(change.Name, "dwidth", StringComparison.Ordinal))
                    {
                        _displayWidth = size;
                    }
                    else if (string.Equals(change.Name, "dheight", StringComparison.Ordinal))
                    {
                        _displayHeight = size;
                    }
                }

                break;
            case MpvNative.EventEndFile:
                var end = MpvNative.ReadEndFile(ev.Data);
                Apply(new OpenSignal(OpenSignalKind.EndFile, end.Reason, end.Error));
                break;
        }
    }

    private void Apply(OpenSignal signal)
    {
        if (_watch.Failed)
        {
            return;
        }

        var decision = OpenFailureWatch.Reduce(_watch, signal, _httpOpen);
        _watch = decision.State;
        switch (decision.Action)
        {
            case OpenWatchAction.Retry:
                Reload(decision.State.Attempt);
                break;
            case OpenWatchAction.Failed:
                IsOpen = false;
                IsPaused = true;
                _wantPause = true;
                LastError = _youtube
                    ? StatusText.PlaybackFailed(UiCopy.YouTubeLoadFailed)
                    : decision.State.FailureStatus;
                if (_youtube)
                {
                    YouTubeLoadFailed = true;
                }
                if (!_opening)
                {
                    PlaybackFaulted?.Invoke(this, new PlaybackFault(
                        Fatal: true,
                        HardwareActive: false,
                        Status: LastError,
                        VideoCodec: VideoCodec,
                        AudioCodec: AudioCodec));
                }

                break;
            case OpenWatchAction.PlayingSoftware when _preferHardware && !_opening:
                LastError = SoftwareFallbackError;
                PlaybackFaulted?.Invoke(this, new PlaybackFault(
                    Fatal: false,
                    HardwareActive: false,
                    Status: null,
                    VideoCodec: VideoCodec,
                    AudioCodec: AudioCodec));
                break;
        }
    }

    // aid is given for this one file: set as a player-wide option, track 2 of one video would also be asked of the next.
    private int LoadFile(string path)
        => MpvNative.Command(_mpv, "loadfile", path, "replace", "-1", "aid=" + (_audioTrack?.ToString(CultureInfo.InvariantCulture) ?? "auto")
            // A GIF goes round. For this file only: a video must still come to its end.
            + (SupportedFormats.IsImage(path) && !_httpOpen ? ",loop-file=inf" : ""));

    private void Reload(HardwareDecodeAttempt attempt)
    {
        if (!_opening && IsOpen)
        {
            _pendingSeek ??= Position > 0 ? Position : null;
            _restoreAfterRetry = true;
            _subtitleFilesBeforeRetry = (SelectedSubtitleFile(secondary: false), SelectedSubtitleFile(secondary: true));
        }

        MpvNative.Set(_mpv, "hwdec", OpenFailureWatch.HwdecOption(attempt));
        if (string.IsNullOrWhiteSpace(_openPath))
        {
            return;
        }

        BindToHost();
        var code = LoadFile(_openPath);
        if (code >= 0)
        {
            return;
        }

        var status = _httpOpen
            ? StatusText.PlaybackFailed()
            : StatusText.PlaybackFailed("파일을 열 수 없습니다.");
        _watch = _watch with { Settled = true, Failed = true, HardwareActive = false, FailureStatus = status };
        IsOpen = false;
        IsPaused = true;
        _wantPause = true;
        LastError = status;
        if (!_opening)
        {
            PlaybackFaulted?.Invoke(this, new PlaybackFault(true, false, status, VideoCodec, AudioCodec));
        }
    }

    private void ReapplyAfterRetry()
    {
        if (!_restoreAfterRetry || !_available)
        {
            return;
        }

        _restoreAfterRetry = false;
        MpvNative.Set(_mpv, "speed", _desiredSpeed.ToString("0.###", CultureInfo.InvariantCulture));
        MpvNative.Set(_mpv, "pause", _wantPause ? "yes" : "no");
        if (_subtitleFilesBeforeRetry.First is { } first)
        {
            SelectSubtitleFile(first);
        }

        if (_subtitleFilesBeforeRetry.Second is { } second)
        {
            SelectSubtitleFile(second, secondary: true);
        }
    }

    private void ApplyHdrOptions(HdrMode mode, bool beforeInitialize)
    {
        foreach (var option in HdrPassThrough.RuntimeOptions(mode))
        {
            if (beforeInitialize)
            {
                MpvNative.Option(_mpv, option.Name, option.Value);
            }
            else
            {
                MpvNative.Set(_mpv, option.Name, option.Value);
            }
        }
    }

    /// <summary>
    /// mpv draws into the host panel through its "wid" option, which is normally set when the panel's handle is created. A file given on
    /// the command line is opened right after the window shows, possibly before that handle exists; mpv then opens a window of its own
    /// (visible for a moment, on the main monitor) before the picture moves into the app. Create the handle and bind it first.
    /// </summary>
    private void BindToHost()
    {
        try
        {
            MpvNative.Option(_mpv, "wid", Host.Handle.ToInt64().ToString(CultureInfo.InvariantCulture));
        }
        catch (InvalidOperationException)
        {
        }
    }
    private void TryCreate()
    {
        try
        {
            _mpv = MpvNative.mpv_create();
            if (_mpv == IntPtr.Zero)
            {
                LastError = "libmpv 초기화에 실패했습니다.";
                return;
            }

            Host.HandleCreated += (_, _) =>
            {
                MpvNative.Option(_mpv, "wid", Host.Handle.ToInt64().ToString(CultureInfo.InvariantCulture));
            };

            MpvNative.Option(_mpv, "hwdec", "d3d11va");
            MpvNative.Option(_mpv, "gpu-api", HdrPassThrough.GpuApi);
            MpvNative.Option(_mpv, "vo", _headless ? "null" : HdrPassThrough.Vo);
            if (_headless)
            {
                MpvNative.Option(_mpv, "ao", "null");
            }

            ApplyHdrOptions(HdrMode.Auto, beforeInitialize: true);
            MpvNative.Option(_mpv, "keep-open", "yes");
            // A still picture stays until another file is opened; mpv would take it away after a second.
            MpvNative.Option(_mpv, "image-display-duration", "inf");
            MpvNative.Option(_mpv, "osc", "no");
            MpvNative.Option(_mpv, "input-default-bindings", "no");
            // Seeking must not draw mpv's own on-screen progress gauge; the shell has its own chrome.
            MpvNative.Option(_mpv, "osd-level", "0");
            MpvNative.Option(_mpv, "osd-bar", "no");
            // Subtitles sit above the floating controller (about 66 DIP tall, 16 DIP from the bottom) instead of behind it; 22 is mpv's default
            // and the unit is scaled to a 720 px high picture, so the same lift clears the controller at any window size.
            MpvNative.Option(_mpv, "sub-margin-y", SubtitleMarginY);
            MpvNative.Option(_mpv, "secondary-sub-pos", SecondSubtitlePosition);
            if (MpvNative.mpv_initialize(_mpv) < 0)
            {
                LastError = "libmpv 초기화에 실패했습니다.";
                return;
            }

            MpvNative.Observe(_mpv, HwdecReply, "hwdec-current", MpvNative.StringFormat);
            MpvNative.Observe(_mpv, TitleReply, "media-title", MpvNative.StringFormat);
            MpvNative.Observe(_mpv, SizeReply, "dwidth", MpvNative.StringFormat);
            MpvNative.Observe(_mpv, SizeReply, "dheight", MpvNative.StringFormat);
            MpvNative.Observe(_mpv, SizeReply, OutputRotation, MpvNative.StringFormat);
            MpvNative.SetWakeupCallback(_mpv, _wakeup);
            _wakeupSet = true;
            _available = true;
        }
        catch (DllNotFoundException)
        {
            LastError = "libmpv-2.dll이 없습니다.";
        }
        catch (BadImageFormatException)
        {
            LastError = "libmpv-2.dll 아키텍처가 맞지 않습니다.";
        }
    }

    private IReadOnlyList<MediaSubtitleTrack> ReadSubtitleTracks()
    {
        if (!_available || !IsOpen)
        {
            return [];
        }

        var countText = MpvNative.ReadString(_mpv, "track-list/count");
        if (!int.TryParse(countText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var count) || count <= 0)
        {
            return [];
        }

        var tracks = new List<MediaSubtitleTrack>();
        for (var i = 0; i < count; i++)
        {
            var type = MpvNative.ReadString(_mpv, $"track-list/{i}/type");
            if (!string.Equals(type, "sub", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var idText = MpvNative.ReadString(_mpv, $"track-list/{i}/id");
            _ = int.TryParse(idText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var id);
            var external = string.Equals(MpvNative.ReadString(_mpv, $"track-list/{i}/external"), "yes", StringComparison.OrdinalIgnoreCase);
            tracks.Add(new MediaSubtitleTrack(
                id,
                MpvNative.ReadString(_mpv, $"track-list/{i}/lang"),
                MpvNative.ReadString(_mpv, $"track-list/{i}/title"),
                Embedded: !external));
        }

        return tracks;
    }

    private IReadOnlyList<MediaAudioTrack> ReadAudioTracks()
    {
        if (!_available || !IsOpen
            || !int.TryParse(MpvNative.ReadString(_mpv, "track-list/count"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var count))
        {
            return [];
        }

        var tracks = new List<MediaAudioTrack>();
        for (var i = 0; i < count; i++)
        {
            if (MpvNative.ReadString(_mpv, $"track-list/{i}/type") == "audio"
                && int.TryParse(MpvNative.ReadString(_mpv, $"track-list/{i}/id"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var id))
            {
                tracks.Add(new MediaAudioTrack(
                    id,
                    MpvNative.ReadString(_mpv, $"track-list/{i}/lang"),
                    MpvNative.ReadString(_mpv, $"track-list/{i}/title"),
                    MpvNative.ReadString(_mpv, $"track-list/{i}/codec"),
                    (int)ReadDouble($"track-list/{i}/demux-channel-count")));
            }
        }

        return tracks;
    }

    private string? ReadCodec(string primary, string fallback)
    {
        if (!_available)
        {
            return null;
        }

        var value = MpvNative.ReadString(_mpv, primary);
        if (!string.IsNullOrWhiteSpace(value))
        {
            return value;
        }

        value = MpvNative.ReadString(_mpv, fallback);
        return string.IsNullOrWhiteSpace(value) ? null : value;
    }

    private double ReadDouble(string name)
    {
        if (!_available)
        {
            return 0;
        }

        var text = MpvNative.ReadString(_mpv, name);
        return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : 0;
    }

    private IReadOnlyList<MediaChapter> ReadChapters()
    {
        if (!_available || !IsOpen)
        {
            return [];
        }

        var countText = MpvNative.ReadString(_mpv, "chapter-list/count");
        if (!int.TryParse(countText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var count) || count <= 0)
        {
            return [];
        }

        var chapters = new List<MediaChapter>(count);
        var duration = Duration;
        for (var i = 0; i < count; i++)
        {
            var title = MpvNative.ReadString(_mpv, $"chapter-list/{i}/title") ?? "";
            var start = ReadDouble($"chapter-list/{i}/time");
            var end = i + 1 < count ? ReadDouble($"chapter-list/{i + 1}/time") : duration;
            chapters.Add(new MediaChapter(title, start, end));
        }

        return chapters;
    }
}
