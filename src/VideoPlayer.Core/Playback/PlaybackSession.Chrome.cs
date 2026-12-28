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
    public void Tick(DateTimeOffset now)
    {
        Engine.Pump();
        if (IsYouTube && Engine.YouTubeLoadFailed)
        {
            Shell.Status.Fail(StatusText.PlaybackFailed(UiCopy.YouTubeLoadFailed), pictureLost: true);
        }
        else if (!Shell.StageEmpty)
        {
            Shell.Status.Expire(now);
        }

        FlushVolume(now);
        RefreshStreamTracks();
        SyncTransport();
        ExpireSkipOsd(now);
        if (_capturing)
        {
            return;
        }

        if (Shell.Transport.CaptionsOn && Cues.Count > 0)
        {
            var text = SubtitleParser.CueAt(Cues, TimeSpan.FromSeconds(Engine.Position));
            Shell.OverlaySubtitle = string.IsNullOrEmpty(text) ? "" : text;
        }
        else if (!Shell.Transport.CaptionsOn)
        {
            Shell.OverlaySubtitle = "";
        }

        if (SecondaryCues.Count > 0)
        {
            var secondary = SubtitleParser.CueAt(SecondaryCues, TimeSpan.FromSeconds(Engine.Position));
            Shell.OverlaySecondarySubtitle = string.IsNullOrEmpty(secondary) ? "" : secondary;
        }
        else
        {
            Shell.OverlaySecondarySubtitle = "";
        }

        UpdateChromeVisibility(now);
        UpdateNextEpisodeChrome(now);
        SyncPlayTo();
        if (Shell.Clip.Open)
        {
            SyncClipSheet();
        }

        EnforceLoopRange();
        CheckpointWhilePlaying(now);

        if (PlaybackLoopOn && AutoNextOffer.Pending)
        {
            AutoNextOffer.ResetForNewTitle();
        }

        if (!PlaybackLoopOn && Engine.IsOpen && Engine.HasEnded)
        {
            if (!_endedHandled)
            {
                _endedHandled = true;
                // keep-open leaves the engine on its last frame still marked as playing; mark it ended so the button reads 재생.
                if (!Engine.IsPaused)
                {
                    Engine.Pause();
                    Shell.IsPaused = true;
                }

                Checkpoint("ended");
                var offeredNext = false;
                if (StreamCutOff)
                {
                    // Not the end of the video but of the connection: keep the place and do not go on to the next one.
                    Shell.ClipBanner.Show(ClipBannerKind.Info, UiCopy.StreamCutOff);
                    return;
                }

                if (CanAutoNext && Current is { } current && current.Kind == MediaSourceKind.LocalFile)
                {
                    var next = SeriesScanner.NextEpisode(_flatEpisodes, current.Path);
                    if (next is { } identity)
                    {
                        AutoNextOffer.Begin(identity.Path, now);
                        offeredNext = true;
                    }
                }
                else if (AutoNext && YouTubeNeighborUrl(+1) is { } nextUrl)
                {
                    AutoNextOffer.Begin(nextUrl, now);
                    offeredNext = true;
                }

                // With nothing queued next the picture just stops on its last frame; say that it ended.
                if (!offeredNext)
                {
                    Shell.ClipBanner.Show(ClipBannerKind.Info, UiCopy.PlaybackEnded);
                }
            }

            if (AutoNextOffer.ShouldAdvance(now) && AutoNextOffer.NextPath is { } nextPath)
            {
                if (!OpenNextTitle(nextPath))
                {
                    AutoNextOffer.Cancel();
                }
            }
        }
    }

    public void EnterFullscreen()
    {
        Shell.EnterFullscreen();
        Shell.Fullscreen.Title = Current is { } cur
            ? TitleFor(cur)
            : UiCopy.AppTitle;
    }

    public void ExitFullscreen() => Shell.ExitFullscreen();

    public void ToggleFullscreen()
    {
        if (Shell.Screen == ShellScreen.Fullscreen)
        {
            ExitFullscreen();
        }
        else
        {
            EnterFullscreen();
        }
    }

    public void ContinueWatching()
    {
        if (Resume.Continue is { } pointer)
        {
            if (OpenUrlRules.IsAcceptedHttpUrl(pointer.Path))
            {
                OpenUrl(pointer.Path);
            }
            else
            {
                Open(pointer.Path);
            }
        }
    }

    public void ToggleSidebar() => Shell.Sidebar.Open = !Shell.Sidebar.Open;

    public void UpdateChromeVisibility(DateTimeOffset now)
        => Shell.ChromeVisible = FullscreenChromeController.ShouldShow(Shell.IsImmersive, Shell.IsPaused, now, _lastActivity, RemainingPlayback());

    private TimeSpan? RemainingPlayback()
        => Engine.IsOpen && Engine.Duration > 0
            ? TimeSpan.FromSeconds(Math.Max(0, Engine.Duration - Engine.Position))
            : null;

    public void NoteActivity(DateTimeOffset now) => _lastActivity = now;

    private void UpdateNextEpisodeChrome(DateTimeOffset now)
    {
        var inEndRegion = !PlaybackLoopOn
                          && Engine.IsOpen
                          && !IsUrlSource
                          && CompletionPolicy.IsInLastTenSeconds(Engine.Position, Engine.Duration)
                          && NextEpisodePath() is not null;
        Shell.NextEpisode.ShowCta = inEndRegion || AutoNextOffer.Pending;
        Shell.NextEpisode.AutoNextPending = AutoNextOffer.Pending;
        Shell.NextEpisode.Label = AutoNextOffer.Pending
            ? $"{UiCopy.NextEpisode} ({Math.Ceiling(AutoNextOffer.Remaining(now).TotalSeconds):0})"
            : UiCopy.NextEpisodeCta;
    }

    private void PlayAdjacentEpisode(int offset)
    {
        AutoNextOffer.ResetForNewTitle();
        if (_capturing || Current is not { } current)
        {
            return;
        }

        if (current.Kind == MediaSourceKind.HttpUrl)
        {
            if (YouTubeNeighborUrl(offset) is { } neighbor)
            {
                OpenUrl(neighbor);
            }

            return;
        }

        if (current.Kind != MediaSourceKind.LocalFile)
        {
            return;
        }

        var identity = offset < 0
            ? SeriesScanner.PreviousEpisode(_flatEpisodes, current.Path)
            : SeriesScanner.NextEpisode(_flatEpisodes, current.Path);
        if (identity is { } next)
        {
            Open(next.Path);
        }
    }

    private string? NextEpisodePath()
    {
        if (Current is { Kind: MediaSourceKind.HttpUrl })
        {
            return YouTubeNeighborUrl(+1);
        }

        if (Current is not { } current || current.Kind != MediaSourceKind.LocalFile)
        {
            return null;
        }

        return SeriesScanner.NextEpisode(_flatEpisodes, current.Path)?.Path;
    }

    private string? PreviousEpisodePath()
    {
        if (Current is { Kind: MediaSourceKind.HttpUrl })
        {
            return YouTubeNeighborUrl(-1);
        }

        if (Current is not { } current || current.Kind != MediaSourceKind.LocalFile)
        {
            return null;
        }

        return SeriesScanner.PreviousEpisode(_flatEpisodes, current.Path)?.Path;
    }

    private string TitleFor(MediaIdentity identity)
        => identity.Kind == MediaSourceKind.HttpUrl
            ? UrlLabel(identity.Path)
            : FileNameSanitizer.ForDisplay(Path.GetFileNameWithoutExtension(identity.Path));

    private void SyncTransport()
    {
        if (!Engine.IsOpen)
        {
            Shell.Transport.Position = 0;
            Shell.Transport.Duration = 0;
            Shell.Transport.HasPrevious = false;
            Shell.Transport.HasNext = false;
            Shell.OverlayTime = "00:00:00 / 00:00:00";
            Shell.IsPaused = true;
            Shell.StageEmpty = true;
            SyncVolumeChrome();
            Shell.Transport.Speed = Speed;
            return;
        }

        Shell.StageEmpty = false;
        Shell.Transport.Position = Engine.Position;
        Shell.Transport.Duration = Engine.Duration;
        Shell.Transport.Volume = Engine.Volume;
        SyncVolumeChrome();
        Shell.Transport.Speed = Speed;
        Shell.Transport.HasPrevious = PreviousEpisodePath() is not null;
        Shell.Transport.HasNext = NextEpisodePath() is not null;
        Shell.OverlayTime = $"{Shell.Transport.PositionText} / {Shell.Transport.DurationText}";
        Shell.IsPaused = Engine.IsPaused;
    }

    private void SyncVolumeChrome()
    {
        Shell.Transport.Volume = Engine.Volume;
        Shell.Volume.Sync(Engine.Volume, _muted);
    }

    private void SyncJumpLabels()
    {
        var seconds = JumpSeconds;
        Shell.Transport.SkipBackLabel = JumpInterval.FormatSkipBack(seconds);
        Shell.Transport.SkipForwardLabel = JumpInterval.FormatSkipForward(seconds);
        Shell.OsdSkipBackLabel = JumpInterval.FormatSkipBack(seconds);
        Shell.OsdSkipForwardLabel = JumpInterval.FormatSkipForward(seconds);
        Shell.Jump.Bind(seconds);
    }

    private void ShowSkipOsd(string label, double seconds = 1.2)
    {
        Shell.OverlaySkip = label;
        _skipOsdUntil = DateTimeOffset.UtcNow.AddSeconds(seconds);
    }

    private void ExpireSkipOsd(DateTimeOffset now)
    {
        if (_skipOsdUntil is not { } until || now < until)
        {
            return;
        }

        Shell.OverlaySkip = "";
        _skipOsdUntil = null;
    }

    private void RefreshSidebar()
    {
        Shell.Sidebar.Resume = Resume.Continue is { } pointer
            ? new SidebarResumeItem(
                OpenUrlRules.IsAcceptedHttpUrl(pointer.Path)
                    ? UrlLabel(pointer.Path)
                    : FileNameSanitizer.ForDisplay(Path.GetFileName(pointer.Path)),
                pointer.Path,
                pointer.Size)
            : null;
        Shell.Sidebar.RecentSeries.Clear();
        foreach (var series in RecentSeries.Items)
        {
            Shell.Sidebar.RecentSeries.Add(new SidebarSeriesItem(series.Title, series.FolderPath));
        }
    }
}
