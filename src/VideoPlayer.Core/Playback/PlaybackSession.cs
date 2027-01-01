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
    private readonly HardwareDecodePolicy _hw = new();
    private readonly SeriesDrillDown _drill = new();
    private IReadOnlyList<SeriesEpisode> _flatEpisodes = [];

    /// <summary>The videos beside the current file, in episode order. Empty until a file has been opened.</summary>
    public IReadOnlyList<SeriesEpisode> FolderEpisodes => _flatEpisodes;
    private DateTimeOffset _lastActivity = DateTimeOffset.UtcNow;
    private bool _endedHandled;
    private bool _playbackFaultsHooked;
    private bool _capturing;
    private bool _muted;
    private double _unmutedVolume = 1;
    private readonly IWirelessDisplayHost _wirelessDisplay;
    private DateTimeOffset? _skipOsdUntil;
    private DateTimeOffset? _volumeDueAt;
    private bool _canWriteResume = true;
    private bool _canWriteRecent = true;
    private bool _canWriteRecentSeries = true;
    private bool _canWriteWindow = true;
    private bool _canWriteSettings = true;
    private bool _canWriteYouTubeList = true;
    private readonly Func<string?> _resolveYtDlp;

    public PlaybackSession(
        IMediaEngine engine,
        string? dataDirectory = null,
        IWirelessDisplayHost? wirelessDisplay = null,
        Func<string?>? ytdlpResolver = null)
    {
        Engine = engine;
        _resolveYtDlp = ytdlpResolver ?? YtDlpLocator.ResolveFromEnvironment;
        DataDirectory = dataDirectory ?? Path.Combine(Path.GetTempPath(), "video-player-test");
        SessionFiles.TryEnsureDirectory(DataDirectory);
        _wirelessDisplay = wirelessDisplay ?? IdleWirelessDisplayHost.Instance;
        LoadPersisted();
        Speed = PlaybackSpeed.Default;
        ApplyClipFolder();
        ApplyHdr();
        RefreshSeriesPanel();
        SyncClipSheet();
        SyncVolumeChrome();
        SyncPlayTo();
        SyncJumpLabels();
        Engine.SetFitMode(FitModes.Normalize(Window.FitMode));
        Engine.SetVideoRotation(RotationDegrees);
    }

    public int RotationDegrees { get; private set; }

    public int RotateQuarterTurn()
    {
        if (_capturing)
        {
            // The pictures of one run keep one orientation.
            return RotationDegrees;
        }

        RotationDegrees = VideoRotation.NextQuarter(RotationDegrees);
        Engine.SetVideoRotation(RotationDegrees);
        Shell.ClipBanner.Show(ClipBannerKind.Info, RotationDegrees == 0 ? UiCopy.RotationCleared : string.Format(UiCopy.RotationSet, RotationDegrees));
        return RotationDegrees;
    }

    public string FitMode => FitModes.Normalize(Window.FitMode);

    public void SetFitMode(string mode)
    {
        var next = FitModes.Normalize(mode);
        Window.FitMode = next;
        Engine.SetFitMode(next);
        Persist();
    }

    public IMediaEngine Engine { get; }
    public string DataDirectory { get; }
    public PlayerShell Shell { get; } = PlayerShell.Boot();
    public ResumeStore Resume { get; private set; } = new();
    public RecentStore Recent { get; private set; } = new();
    public RecentSeriesStore RecentSeries { get; private set; } = new();
    public WindowMemory Window { get; private set; } = new();
    public AppSettings Settings { get; private set; } = new();
    public AutoNextOffer AutoNextOffer { get; } = new();
    public HdrMode HdrMode => Settings.Hdr;
    public bool OpenYouTubeListAtStart
    {
        get => Settings.OpenYouTubeListAtStart;
        set
        {
            if (Settings.OpenYouTubeListAtStart == value)
            {
                return;
            }

            Settings.SetOpenYouTubeListAtStart(value);
            Persist();
        }
    }

    public bool PlaylistThumbnails
    {
        get => Settings.PlaylistThumbnails;
        set
        {
            if (Settings.PlaylistThumbnails == value)
            {
                return;
            }

            Settings.SetPlaylistThumbnails(value);
            Persist();
        }
    }

    public bool AlwaysOnTop
    {
        get => Settings.AlwaysOnTop;
        set
        {
            if (Settings.AlwaysOnTop == value)
            {
                return;
            }

            Settings.SetAlwaysOnTop(value);
            Persist();
        }
    }

    public int JumpSeconds => Settings.JumpSeconds;
    public bool IsProjecting => Shell.PlayTo.IsConnected;
    public string PlayToMenuLabel => Shell.PlayTo.MenuLabel;
    public MediaIdentity? Current { get; private set; }
    public IReadOnlyList<SubtitleCue> Cues { get; private set; } = [];
    public IReadOnlyList<SubtitleCue> SecondaryCues { get; private set; } = [];
    public double Speed { get; private set; }
    public bool AutoNext
    {
        get => Settings.AutoNext;
        set
        {
            if (Settings.AutoNext == value)
            {
                return;
            }

            Settings.SetAutoNext(value);
            if (!value)
            {
                // Switched off while it counts: the next title must not open all the same.
                AutoNextOffer.Withdraw();
            }

            Persist();
        }
    }

    public bool IsCapturing => _capturing;
    public string? LastUnsupportedCodec { get; private set; }
    public SeriesDrillDown Series => _drill;
    public MediaSourceKind SourceKind => Current?.Kind ?? MediaSourceKind.None;
    public bool IsUrlSource => SourceKind == MediaSourceKind.HttpUrl;
    /// <summary>A picture file is on screen: the player is a viewer, and ← → walk the pictures of its folder.</summary>
    public bool IsImage => SourceKind == MediaSourceKind.LocalFile && SupportedFormats.IsImage(Current?.Path);
    /// <summary>A picture that does not move: nothing to play, pause or seek.</summary>
    public bool IsStillImage => IsImage && SupportedFormats.IsStillImage(Current?.Path);
    public bool IsYouTube => YouTubeUrl.IsYouTube(Current?.Path);

    /// <summary>True while a YouTube link is opened but nothing has played yet (yt-dlp and the stream are still being fetched).</summary>
    public bool IsLoadingStream => IsYouTube && Engine.IsOpen && !Engine.IsPaused && Engine.Position <= 0.05;

    private string? ResolvedYouTubeTitle
        => Current is { } current && Engine.IsOpen && IsYouTube && YouTubeTitle.IsResolved(Engine.MediaTitle, current.Path) ? Engine.MediaTitle!.Trim() : null;

    /// <summary>The name of an address in the playlist. A YouTube address ends in "watch", so its video title is used as soon as one is known.</summary>
    public string UrlLabel(string url)
    {
        if (YouTubeUrl.TryGetVideoId(url) is not { } id)
        {
            return OpenUrlRules.DisplayName(url);
        }

        var isCurrent = Current is { } current && YouTubeUrl.TryGetVideoId(current.Path) == id;
        return (isCurrent ? ResolvedYouTubeTitle : null)
            ?? (Resume.Continue is { Title.Length: > 0 } pointer && pointer.Key == id ? pointer.Title : null)
            ?? YouTubeList.Items.FirstOrDefault(item => item.Id == id && item.Title != id)?.Title
            ?? (isCurrent ? UiCopy.YouTubeLoadingTitle : UiCopy.YouTubeUnknownTitle);
    }

    public string TitleCaption
        => Current is { } current && YouTubeUrl.IsYouTube(current.Path)
            ? YouTubeTitle.Display(Engine.MediaTitle, current.Path)
            : UiCopy.AppTitle;
    public bool CanUseSeriesTree => FileOnlyFeatures.Allows(SourceKind, FileOnlyFeature.SeriesTree);
    public bool CanAutoNext => AutoNext && FileOnlyFeatures.Allows(SourceKind, FileOnlyFeature.AutoNext);
    /// <summary>Files, and YouTube once it has loaded. A plain address stays without it.</summary>
    public bool CanCapture => Engine.IsOpen && !IsImage
        && (IsYouTube ? !IsLoadingStream && Engine.Duration > 0 : FileOnlyFeatures.Allows(SourceKind, FileOnlyFeature.Capture));
    public bool CanClipSave => FileOnlyFeatures.Allows(SourceKind, FileOnlyFeature.ClipSave) && Engine.IsOpen && !IsImage;
    public bool CanSaveAs => UrlSaveAs.CanSave(SourceKind, Current?.Path);
    public IReadOnlyList<MediaChapter> Chapters { get; private set; } = [];
    public IReadOnlyList<MediaSubtitleTrack> EmbeddedSubtitleTracks { get; private set; } = [];
    public IReadOnlyList<MediaAudioTrack> AudioTracks { get; private set; } = [];
    public int? SelectedAudioTrack => Engine.IsOpen ? Engine.SelectedAudioTrack : null;
    public bool CanChooseAudioTrack => AudioTracks.Count > 1;

    public bool SelectAudioTrack(int id) => Engine.IsOpen && Engine.SelectAudioTrack(id);

    public bool CanChapterSkip => UrlSkipPolicy.CanChapterSkip(Chapters);
    public bool UsesIntroDb => UrlSkipPolicy.UsesIntroDb;
    public bool InventsSkipMarkers => UrlSkipPolicy.AllowsInventedMarkers(SourceKind);
    public bool CanAutoloadSidecars => SubtitleLocator.AutoloadSidecars(SourceKind);
    public bool CanSuggestSecondaryEnglish => SubtitleLocator.SuggestSecondaryEnglish(SourceKind);

    public OpenMediaResult Open(string path)
    {
        var check = PathValidator.ValidateLocalFilePath(path);
        if (!check.Success || check.FullPath is null)
        {
            Shell.Status.Fail(check.Error ?? "열 수 없습니다.");
            return new OpenMediaResult { Success = false, Path = path ?? "", Error = check.Error, Status = Shell.Status.Text };
        }

        if (!SupportedFormats.IsImage(check.FullPath) && RejectUnsupportedContainer(check.FullPath, check.FullPath) is { } rejected)
        {
            return rejected;
        }

        var identity = File.Exists(check.FullPath)
            ? MediaIdentity.FromFile(check.FullPath)
            : new MediaIdentity(check.FullPath, 0, MediaSourceKind.LocalFile);
        var putBackEmptyList = StartFreshListAfterClear();
        // A file opened on its own still gets 이전 화 / 다음 화 from the videos beside it, unless a series it belongs to is already loaded.
        if (!_flatEpisodes.Any(episode => string.Equals(episode.Path, check.FullPath, PathValidator.PathComparison)))
        {
            _undoRemoval = null;
            _removedEpisodes.Remove(check.FullPath);
            _flatEpisodes = EpisodesAround(check.FullPath);
        }

        var result = PlayOpened(check.FullPath, identity, addToRecent: true, loadSidecars: true);
        if (!result.Success)
        {
            putBackEmptyList();
        }

        return result;
    }

    public OpenMediaResult OpenUrl(string? url)
    {
        var check = OpenUrlRules.Validate(url);
        if (!check.Success || check.FullPath is null)
        {
            Shell.Status.Fail(check.Error ?? UiCopy.OpenUrlHttpOnlyReason);
            return new OpenMediaResult { Success = false, Path = url ?? "", Error = check.Error, Status = Shell.Status.Text };
        }

        var accepted = check.FullPath;
        if (YouTubeUrl.IsYouTube(accepted))
        {
            var ytdlp = _resolveYtDlp();
            if (string.IsNullOrWhiteSpace(ytdlp))
            {
                Shell.Status.Fail(UiCopy.YtDlpRequired);
                return new OpenMediaResult
                {
                    Success = false,
                    Path = accepted,
                    AddedToRecent = false,
                    Error = UiCopy.YtDlpRequired,
                    Status = Shell.Status.Text
                };
            }

            return PlayOpened(
                accepted,
                MediaIdentity.FromUrl(accepted),
                addToRecent: false,
                loadSidecars: false,
                ytdlpPath: ytdlp);
        }

        var containerPath = OpenUrlRules.ContainerPath(accepted);
        if (containerPath is not null
            && RejectUnsupportedContainer(containerPath, accepted) is { } rejected)
        {
            return rejected;
        }

        return PlayOpened(accepted, MediaIdentity.FromUrl(accepted), addToRecent: false, loadSidecars: false);
    }

    /// <summary>The running 다른 이름으로 저장 transfer, so that closing the app can wait for its temporary file to go.</summary>
    public Task? SaveTransfer { get; private set; }

    /// <summary>The transfer runs off the calling thread; the status line is written back on it.</summary>
    public async Task<UrlSaveResult> SaveAsAsync(
        string? destinationPath,
        Action<UrlGetProgress>? onProgress = null,
        IUrlGetClient? client = null,
        CancellationToken cancel = default)
    {
        if (!CanSaveAs || Current is not { Kind: MediaSourceKind.HttpUrl } current)
        {
            var denied = StatusText.SaveFailed(UiCopy.OpenUrlHttpOnlyReason);
            Shell.Status.Fail(denied);
            return new UrlSaveResult(false, destinationPath, Shell.Status.Text);
        }

        var dest = UrlSaveAs.ValidateDestination(destinationPath);
        if (!dest.Success || dest.FullPath is null)
        {
            var invalid = StatusText.SaveFailed(dest.Error ?? UiCopy.NetworkFailed);
            Shell.Status.Fail(invalid);
            return new UrlSaveResult(false, destinationPath, Shell.Status.Text);
        }

        // Cleared now and not after the transfer: by then the line may belong to another video.
        Shell.Status.Clear();
        var getter = client ?? new PlainHttpGetClient();
        var target = dest.FullPath;
        var transfer = Task.Run(() => getter.GetAsync(current.Path, target, onProgress, cancel), CancellationToken.None);
        SaveTransfer = transfer;
        var got = await transfer;
        if (got.Cancelled)
        {
            return new UrlSaveResult(false, target, UiCopy.SaveAsCancelled, Cancelled: true);
        }

        if (!got.Success)
        {
            var reason = got.NeedsCredentials
                ? got.Error ?? UiCopy.SaveAsNeedsSecrets
                : got.Error ?? UiCopy.NetworkFailed;
            Shell.Status.Fail(StatusText.SaveFailed(reason));
            return new UrlSaveResult(false, dest.FullPath, Shell.Status.Text);
        }

        return new UrlSaveResult(true, dest.FullPath, "");
    }

    public bool SkipToNextChapter()
    {
        if (!CanChapterSkip || UrlSkipPolicy.NextChapter(Chapters, Engine.Position) is not { } next)
        {
            return false;
        }

        SeekAbsolute(next.Start);
        return true;
    }

    public bool SkipToPreviousChapter()
    {
        if (!CanChapterSkip || UrlSkipPolicy.PreviousChapter(Chapters, Engine.Position) is not { } previous)
        {
            return false;
        }

        SeekAbsolute(previous.Start);
        return true;
    }

    /// <summary>
    /// Opens what was chosen or dropped. Of several videos the first episode plays; opening one after the other left the last one
    /// playing and put all of them through the engine.
    /// </summary>
    public IReadOnlyList<OpenMediaResult> Drop(IEnumerable<string> paths)
    {
        var results = new List<OpenMediaResult>();
        var videos = new List<string>();
        var pictures = new List<string>();
        foreach (var path in paths)
        {
            var check = PathValidator.ValidateLocalFilePath(path);
            if (check.Success && check.FullPath is not null && Directory.Exists(check.FullPath))
            {
                OpenSeriesFolder(check.FullPath);
                results.Add(new OpenMediaResult { Success = true, Path = check.FullPath, Status = Shell.Status.Text });
                continue;
            }

            if (check.Success && SupportedFormats.IsSupportedContainer(check.FullPath) && File.Exists(check.FullPath))
            {
                videos.Add(path);
                continue;
            }

            if (check.Success && SupportedFormats.IsImage(check.FullPath) && File.Exists(check.FullPath))
            {
                pictures.Add(path);
                continue;
            }

            results.Add(Open(path));
        }

        if (videos.OrderBy(video => EpisodeParser.Parse(Path.GetFileName(video))).FirstOrDefault() is { } first)
        {
            results.Add(Open(first));
        }
        else if (pictures.OrderBy(path => Path.GetFileName(path), NaturalNameComparer.Instance).FirstOrDefault() is { } picture)
        {
            results.Add(Open(picture));
        }

        return results;
    }

    private OpenMediaResult? RejectUnsupportedContainer(string pathForExtension, string identityPath)
    {
        if (SupportedFormats.IsOutOfScopeContainer(pathForExtension) || !SupportedFormats.IsSupportedContainer(pathForExtension))
        {
            var name = Path.GetExtension(pathForExtension).TrimStart('.').ToUpperInvariant();
            LastUnsupportedCodec = string.IsNullOrEmpty(name) ? "알 수 없음" : name;
            Shell.Status.Fail(StatusText.Unsupported(LastUnsupportedCodec));
            return OpenMediaResult.Unsupported(identityPath, LastUnsupportedCodec);
        }

        return null;
    }

    private void EnsurePlaybackFaultHook()
    {
        if (_playbackFaultsHooked)
        {
            return;
        }

        _playbackFaultsHooked = true;
        Engine.PlaybackFaulted += OnPlaybackFaulted;
    }

    private void OnPlaybackFaulted(object? sender, PlaybackFault fault)
    {
        if (fault.Fatal)
        {
            if (IsYouTube)
            {
                Shell.Status.Fail(StatusText.PlaybackFailed(UiCopy.YouTubeLoadFailed), pictureLost: true);
                return;
            }

            if (IsUrlSource)
            {
                Shell.Status.Fail(StatusText.PlaybackFailed(), pictureLost: true);
                return;
            }

            Shell.Status.Fail(
                string.IsNullOrWhiteSpace(fault.Status) ? StatusText.PlaybackFailed("파일을 열 수 없습니다.") : fault.Status,
                pictureLost: true);
            return;
        }

        if (fault.HardwareActive)
        {
            return;
        }

        if (!string.IsNullOrWhiteSpace(Shell.Status.Text)
            && !Shell.Status.Text.StartsWith(UiCopy.SoftwareFallback, StringComparison.Ordinal))
        {
            return;
        }

        Shell.Status.Fail(_hw.OnHardwareFailed(
            fault.VideoCodec ?? Engine.VideoCodec,
            fault.AudioCodec ?? Engine.AudioCodec).StatusText);
    }

    private void ForgetCurrent()
    {
        Current = null;
        Chapters = [];
        EmbeddedSubtitleTracks = [];
        AudioTracks = [];
        _pickedSubtitles.Clear();
        SyncFileOnlyFeatures();
    }

    private OpenMediaResult PlayOpened(
        string enginePath,
        MediaIdentity identity,
        bool addToRecent,
        bool loadSidecars,
        string? ytdlpPath = null)
    {
        EnsurePlaybackFaultHook();
        Checkpoint("episode-change");
        CancelCapture();
        if (Current?.Key != identity.Key && RotationDegrees != 0)
        {
            // A rotation belongs to the video it was set for. Turned back before the load, so the new picture never starts sideways.
            RotationDegrees = 0;
            Engine.SetVideoRotation(0);
        }

        var image = identity.Kind == MediaSourceKind.LocalFile && SupportedFormats.IsImage(identity.Path);
        // A single picture is decoded by the processor: trying the graphics decoders one after the other would only load it three times.
        var opened = Engine.Open(enginePath, preferHardware: !image, ytdlpPath);
        if (!opened.Success)
        {
            LastUnsupportedCodec = opened.UnsupportedCodecName;
            // The video before is gone from the engine, so its name must not stay on the window.
            ForgetCurrent();
            var message = opened.UnsupportedCodecName is not null
                ? opened.Status
                : ytdlpPath is not null
                    ? StatusText.PlaybackFailed(UiCopy.YouTubeLoadFailed)
                    : identity.Kind == MediaSourceKind.HttpUrl
                        ? StatusText.PlaybackFailed()
                        : opened.Status;
            Shell.Status.Fail(message);
            return opened with { AddedToRecent = false, Status = Shell.Status.Text };
        }

        if (opened.VideoCodec is not null &&
            (SupportedFormats.IsOutOfScopeCodec(opened.VideoCodec) || !SupportedFormats.IsSupportedVideoCodec(opened.VideoCodec)))
        {
            LastUnsupportedCodec = SupportedFormats.DisplayCodecName(opened.VideoCodec);
            Engine.Close();
            ForgetCurrent();
            Shell.Status.Fail(StatusText.Unsupported(opened.VideoCodec));
            return OpenMediaResult.Unsupported(enginePath, opened.VideoCodec);
        }

        Current = identity;
        _nextPlayingCheckpoint = default;
        // What is opened again is wanted in the list again.
        _removedEpisodes.Remove(identity.Path);
        _flatEpisodes = _flatEpisodes.Where(episode => !IsEpisodeRemoved(episode.Path)).ToList();
        Resume.AllowContinue();
        Engine.SetVideoRotation(RotationDegrees);
        _pickedSubtitles.Clear();
        RefreshStreamTracks();
        _endedHandled = false;
        AutoNextOffer.ResetForNewTitle();
        Shell.Clip.ClearMarks();
        LoopEnabled = false;
        Shell.Clip.Open = false;
        Shell.ClipBanner.Clear();

        if (!opened.HardwareActive && !image)
        {
            Shell.Status.Fail(_hw.OnHardwareFailed(opened.VideoCodec, opened.AudioCodec).StatusText);
        }
        else
        {
            Shell.Status.Clear();
        }

        var resumeAt = image ? 0 : Resume.PositionOrZero(identity);
        if (resumeAt > 0)
        {
            Engine.Seek(resumeAt);
            ShowSkipOsd(string.Format(UiCopy.ResumedAt, TransportState.Format(resumeAt)), 4);
        }

        Engine.Speed = Speed;
        if (loadSidecars && !image && SubtitleLocator.AutoloadSidecars(identity.Kind))
        {
            LoadSidecarSubtitles(identity.Path);
        }
        else
        {
            Cues = [];
            SecondaryCues = [];
            Shell.OverlaySubtitle = "";
            Shell.OverlaySecondarySubtitle = "";
            // An address has no subtitle files: the sheet must not go on offering those of the video before.
            CloseSubtitleSheet();
            Shell.Subtitles.Bind([], null);
        }

        var added = false;
        if (addToRecent && !YouTubeUrl.IsYouTube(identity.Path))
        {
            added = Recent.TryAdd(identity.Path, identity.Size, opened.VideoCodec ?? Engine.VideoCodec, opened.AudioCodec ?? Engine.AudioCodec);
        }

        RefreshSidebar();
        RefreshSeriesPanel();
        SyncTransport();
        SyncClipSheet();
        Shell.IsPaused = false;
        Persist();
        return opened with
        {
            Success = true,
            Path = identity.Path,
            Size = identity.Size,
            AddedToRecent = added,
            Status = Shell.Status.Text,
            HardwareActive = opened.HardwareActive
        };
    }
}
