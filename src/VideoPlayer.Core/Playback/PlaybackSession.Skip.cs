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
    public void SkipActiveSegment()
    {
        if (!Shell.Skip.Visible || Shell.Skip.Kind is not { } kind)
        {
            return;
        }

        var target = Shell.Skip.SkipTo;
        _dismissedSkips.Add(kind);
        _skipAuto.LeaveRegion();
        Shell.Skip.Hide();
        SeekAbsolute(target);
    }

    public SkipSegment? MarkSkipToHere()
    {
        if (!Engine.IsOpen || Current is not { Kind: MediaSourceKind.LocalFile } current)
        {
            return null;
        }

        var marked = _seasonSkips.MarkToHere(current.Path, Engine.Position);
        if (marked is null)
        {
            return null;
        }

        Persist();
        LoadSkipSegments(current.Path);
        var now = DateTimeOffset.UtcNow;
        UpdateNextEpisodeChrome(now);
        UpdateSkipCapsule(now);
        ResolveExclusiveCornerCapsule();
        return marked;
    }

    public void CancelSkipAuto()
    {
        _skipAuto.Cancel();
        if (Shell.Skip.Visible && Shell.Skip.Kind is { } kind)
        {
            var segment = _skipSegments.FirstOrDefault(item => item.Kind == kind);
            if (segment is not null)
            {
                Shell.Skip.Show(segment, autoPending: false, 0);
                ResolveExclusiveCornerCapsule();
                return;
            }
        }

        Shell.Skip.AutoPending = false;
        Shell.Skip.AutoSeconds = 0;
    }

    private void ResetSkipForNewTitle()
    {
        _skipSegments = [];
        _skipBoundDuration = 0;
        _dismissedSkips.Clear();
        _skipAuto.ResetForNewTitle();
        Shell.Skip.Hide();
    }

    private void LoadSkipSegments(string mediaPath)
    {
        var markers = _seasonSkips.ForMedia(mediaPath);
        _skipSegments = SkipDetector.Detect(Engine.Chapters, markers, Engine.Duration);
        _skipBoundDuration = Engine.Duration;
    }

    private bool HasCreditsSegment()
        => _skipSegments.Any(segment => segment.Kind == SkipKind.Credits);

    private bool InCreditsRegion()
    {
        var credits = _skipSegments.FirstOrDefault(segment => segment.Kind == SkipKind.Credits);
        return credits is not null
               && !_dismissedSkips.Contains(SkipKind.Credits)
               && credits.Contains(Engine.Position);
    }

    private bool CreditsEnded()
    {
        var credits = _skipSegments.FirstOrDefault(segment => segment.Kind == SkipKind.Credits);
        return credits is not null && Engine.Position >= credits.End;
    }

    private void RefreshSkipSegmentsIfNeeded()
    {
        if (!Engine.IsOpen || Current is not { } current)
        {
            return;
        }

        var durationReady = _skipBoundDuration <= 0 && Engine.Duration > 0;
        var chaptersArrived = Engine.Chapters.Count > 0 && _skipSegments.All(segment => segment.Source != SkipSource.Chapter);
        if (!durationReady && !chaptersArrived)
        {
            return;
        }

        if (current.Kind == MediaSourceKind.HttpUrl)
        {
            _skipSegments = SkipDetector.Detect(Engine.Chapters, [], Engine.Duration);
            _skipBoundDuration = Engine.Duration;
            return;
        }

        if (current.Kind != MediaSourceKind.LocalFile)
        {
            return;
        }

        LoadSkipSegments(current.Path);
    }

    private void UpdateSkipCapsule(DateTimeOffset now)
    {
        if (!Engine.IsOpen)
        {
            Shell.Skip.Hide();
            return;
        }

        var active = SkipDetector.Active(_skipSegments, Engine.Position, _dismissedSkips);
        if (active is null)
        {
            _skipAuto.LeaveRegion();
            Shell.Skip.Hide();
            return;
        }

        var auto = SkipAutoEnabled && !_skipAuto.WasCancelled(active.Kind);
        if (auto)
        {
            if (!_skipAuto.Pending || _skipAuto.Kind != active.Kind)
            {
                _skipAuto.LeaveRegion();
                _skipAuto.Begin(active.Kind, now);
            }

            Shell.Skip.Show(active, true, (int)Math.Ceiling(_skipAuto.Remaining(now).TotalSeconds));
            if (_skipAuto.ShouldApply(now))
            {
                SkipActiveSegment();
            }

            return;
        }

        if (_skipAuto.Kind == active.Kind)
        {
            _skipAuto.LeaveRegion();
        }

        Shell.Skip.Show(active, autoPending: false, 0);
    }

    private void ResolveExclusiveCornerCapsule()
    {
        var (showSkip, showNext) = SkipDetector.ExclusiveCorner(Shell.Skip.Visible, Shell.NextEpisode.ShowCta);
        if (!showSkip && Shell.Skip.Visible)
        {
            Shell.Skip.Hide();
        }

        Shell.NextEpisode.ShowCta = showNext;
    }
}
