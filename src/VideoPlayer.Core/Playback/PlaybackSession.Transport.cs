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
    public void PlayPause()
    {
        if (_capturing || !Engine.IsOpen)
        {
            return;
        }

        if (Engine.IsPaused)
        {
            if (_endedHandled)
            {
                // After a broken connection, try again from the same place.
                Engine.Seek(StreamCutOff ? Engine.Position : 0);
                _endedHandled = false;
                // Replaying drops the running countdown like a seek does, but it is not a cancel: the next ending offers the next title again.
                AutoNextOffer.Withdraw();
            }

            Engine.Play();
            FollowPlace();
            Shell.IsPaused = false;
        }
        else
        {
            Engine.Pause();
            Shell.IsPaused = true;
            Checkpoint("pause");
        }

        UpdateChromeVisibility(DateTimeOffset.UtcNow);
    }

    public void Stop()
    {
        if (_capturing || !Engine.IsOpen)
        {
            return;
        }

        // Saved before the engine goes back to the start: that is not the place the viewer left.
        Checkpoint("stop");
        KeepPlace();
        Engine.Stop();
        Shell.IsPaused = true;
        _endedHandled = false;
        // The end is left as with a seek; without this the countdown to the next title stands still over the picture.
        AutoNextOffer.Withdraw();
        SyncTransport();
        var now = DateTimeOffset.UtcNow;
        UpdateNextEpisodeChrome(now);
        UpdateChromeVisibility(now);
    }

    public void Clear()
    {
        if (_capturing)
        {
            return;
        }

        if (Engine.IsOpen)
        {
            SaveResumeAtCurrentPosition();
        }

        Engine.Close();
        Current = null;
        Chapters = [];
        EmbeddedSubtitleTracks = [];
        AudioTracks = [];
        _pickedSubtitles.Clear();
        Cues = [];
        SecondaryCues = [];
        Shell.OverlaySubtitle = "";
        Shell.OverlaySecondarySubtitle = "";
        Shell.Clip.ClearMarks();
        ClearPlaybackLoop();
        CloseSheets();
        AutoNextOffer.ResetForNewTitle();
        _endedHandled = false;
        Shell.IsPaused = true;
        Shell.StageEmpty = true;
        Shell.NextEpisode.ShowCta = false;
        Shell.NextEpisode.AutoNextPending = false;
        SyncFileOnlyFeatures();
        SyncTransport();
        SyncClipSheet();
        RefreshSidebar();
        RefreshSeriesPanel();
        UpdateChromeVisibility(DateTimeOffset.UtcNow);
    }

    public void SeekRelative(double seconds)
    {
        // While a YouTube link loads there is no position to move from, and the saved place would be lost.
        if (_capturing || !Engine.IsOpen || IsLoadingStream)
        {
            return;
        }

        var target = SeekCommands.ApplyRelative(Engine.Position, Engine.Duration, seconds);
        Engine.Seek(target);
        FollowPlace(target);
        _endedHandled = false;
        AutoNextOffer.Withdraw();
        SyncTransport();
        var now = DateTimeOffset.UtcNow;
        UpdateNextEpisodeChrome(now);
    }

    public void SkipBack()
    {
        if (_capturing)
        {
            return;
        }

        if (IsImage)
        {
            // Over a picture ← and → turn to the ones beside it.
            PlayAdjacentEpisode(-1);
            return;
        }

        SeekRelative(-JumpSeconds);
        ShowSkipOsd(JumpInterval.FormatSkipBack(JumpSeconds));
    }

    public void SkipForward()
    {
        if (_capturing)
        {
            return;
        }

        if (IsImage)
        {
            // Over a picture ← and → turn to the ones beside it.
            PlayAdjacentEpisode(+1);
            return;
        }

        SeekRelative(JumpSeconds);
        ShowSkipOsd(JumpInterval.FormatSkipForward(JumpSeconds));
    }

    public int SetJumpSeconds(int seconds)
    {
        var applied = Settings.SetJumpSeconds(seconds);
        Persist();
        SyncJumpLabels();
        return applied;
    }

    /// <summary>One sheet at a time: two would lie over each other, and Enter would act on the one that is hidden.</summary>
    private void CloseSheets()
    {
        CloseClipSheet();
        CloseCaptureSheet();
        CloseSubtitleSheet();
        CloseJumpSecondsSheet();
    }

    public void OpenJumpSecondsSheet()
    {
        Shell.Jump.Bind(JumpSeconds);
        CloseSheets();
        Shell.Jump.Open = true;
    }

    public void CloseJumpSecondsSheet()
    {
        Shell.Jump.Close();
        Shell.Jump.Bind(JumpSeconds);
    }

    public void NudgeJumpSecondsDraft(int delta)
        => Shell.Jump.Nudge(delta);

    public int ConfirmJumpSeconds()
    {
        var applied = SetJumpSeconds(Shell.Jump.Draft);
        CloseJumpSecondsSheet();
        return applied;
    }

    public HdrMode SetHdrMode(HdrMode mode)
    {
        var applied = Settings.SetHdr(mode);
        ApplyHdr();
        Persist();
        return applied;
    }

    public WirelessDisplayResult TogglePlayTo()
    {
        var result = MiracastProjection.Guarded(() =>
            Shell.PlayTo.IsConnected ? _wirelessDisplay.Stop() : _wirelessDisplay.Start());
        return ApplyPlayToResult(result);
    }

    public WirelessDisplayResult ApplyPlayToResult(WirelessDisplayResult result)
    {
        SyncPlayTo();
        if (result.IsFailure)
        {
            Shell.Status.Fail(StatusText.CastFailed(result.Error));
            return WirelessDisplayResult.Failed(Shell.Status.Text);
        }

        if (StatusText.IsCastFailure(Shell.Status.Text))
        {
            Shell.Status.Clear();
        }

        return result;
    }

    public void SeekAbsolute(double seconds)
    {
        if (_capturing || !Engine.IsOpen)
        {
            return;
        }

        Engine.Seek(Math.Max(0, seconds));
        FollowPlace(seconds);
        _endedHandled = false;
        AutoNextOffer.Withdraw();
        SyncTransport();
        var now = DateTimeOffset.UtcNow;
        UpdateNextEpisodeChrome(now);
    }

    public void SetSpeed(double speed, bool showOsd = false)
    {
        Speed = PlaybackSpeed.Clamp(speed);
        Engine.Speed = Speed;
        Shell.Transport.Speed = Speed;
        if (showOsd)
        {
            ShowSkipOsd(PlaybackSpeed.OsdText(Speed));
        }
    }

    public void NudgeSpeed(int direction) => SetSpeed(PlaybackSpeed.Nudge(Speed, direction), showOsd: true);

    public void ResetSpeed() => SetSpeed(PlaybackSpeed.Default, showOsd: true);

    public void AdjustVolume(double delta, bool showOsd = false) => SetVolume(Engine.Volume + delta, showOsd);

    public void NudgeVolumeFromWheel(double delta, bool showOsd = false)
    {
        AdjustVolume(delta, showOsd);
        Shell.Volume.PopoverOpen = false;
    }

    public void NudgeVolumeBySteps(int direction)
    {
        if (direction == 0)
        {
            return;
        }

        SetVolume(StageVolume.Nudge(Engine.Volume, direction), showOsd: true);
    }

    public void SpeakerRightClick()
    {
        // Locked: right-click does not mute and does not toggle the popover.
    }

    /// <param name="showOsd">Say the level over the picture: the floating controller has no room for the number the docked bar shows.</param>
    public void SetVolume(double volume, bool showOsd = false)
    {
        var clamped = Math.Clamp(volume, 0, 1);
        Engine.Volume = clamped;
        if (clamped > 0)
        {
            _unmutedVolume = clamped;
            _muted = false;
        }
        else
        {
            _muted = true;
        }

        SyncVolumeChrome();
        MarkVolumeDirty();
        if (showOsd)
        {
            ShowSkipOsd(StageVolume.Osd(Engine.Volume));
        }
    }

    public void ToggleMute()
    {
        if (_muted || Engine.Volume <= 0)
        {
            var restore = _unmutedVolume > 0 ? _unmutedVolume : 1;
            _muted = false;
            Engine.Volume = restore;
        }
        else
        {
            _unmutedVolume = Engine.Volume > 0 ? Engine.Volume : _unmutedVolume;
            _muted = true;
            Engine.Volume = 0;
        }

        SyncVolumeChrome();
        MarkVolumeDirty();
    }

    public bool HandleHotkey(string key)
    {
        if (!VolumeChrome.IsMuteKey(key))
        {
            return false;
        }

        ToggleMute();
        return true;
    }

    public void ToggleVolumePopover()
    {
        Shell.Volume.PopoverOpen = false;
    }

    public void CloseVolumePopover() => Shell.Volume.PopoverOpen = false;

    public void ToggleCaptions()
    {
        Shell.Transport.CaptionsOn = !Shell.Transport.CaptionsOn;
        if (!Shell.Transport.CaptionsOn)
        {
            Shell.OverlaySubtitle = "";
        }
    }
}
