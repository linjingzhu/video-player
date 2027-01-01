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
    public void Checkpoint(string reason)
    {
        if (Current is not { } current || !Engine.IsOpen || IsImage)
        {
            return;
        }

        if (NothingPlayedYet)
        {
            return;
        }

        // A cut-off file is over at its last frame; reopening it there would only end again.
        var position = Engine.HasEnded && Engine.Duration > 0 && !StreamCutOff ? Engine.Duration : Engine.Position;
        var result = CompletionPolicy.Checkpoint(current, position, Engine.Duration);
        Resume.Apply(result, ResolvedYouTubeTitle);
        Persist();
        RefreshSidebar();
        RefreshSeriesPanel();
        _ = reason;
    }

    public static readonly TimeSpan PlayingCheckpointEvery = TimeSpan.FromSeconds(15);
    private DateTimeOffset _nextPlayingCheckpoint;

    /// <summary>
    /// The place is also saved while the video simply plays. Pause, stop, the next video and closing the window save it too,
    /// but a crash or a power cut does none of those and used to lose the whole evening.
    /// </summary>
    private void CheckpointWhilePlaying(DateTimeOffset now)
    {
        if (Current is not { } current || !Engine.IsOpen || IsImage || Engine.IsPaused || Engine.HasEnded || Engine.IsSeeking || Engine.Position <= 0)
        {
            return;
        }

        if (now < _nextPlayingCheckpoint)
        {
            return;
        }

        var first = _nextPlayingCheckpoint == default;
        _nextPlayingCheckpoint = now + PlayingCheckpointEvery;
        if (first)
        {
            return;
        }

        Resume.Apply(CompletionPolicy.Checkpoint(current, Engine.Position, Engine.Duration), ResolvedYouTubeTitle);
        if (_canWriteResume)
        {
            SessionFiles.TryWrite(DataDirectory, "resume.json", Resume.ToJson());
        }

        RefreshSidebar();
        RefreshSeriesPanel();
    }

    /// <summary>Stopped, still loading, or on the way to the saved place: 0 is not where the viewer is, and must not replace that place.</summary>
    private bool NothingPlayedYet => PlaceIsKept || (Engine.Position <= 0 && (Engine.Duration <= 0 || Engine.IsSeeking));

    /// <summary>
    /// After a stop the engine stands at the start, and the saved place stays the one the viewer left. It is kept as the time of the next save,
    /// "never", because every title that is opened starts that time anew.
    /// </summary>
    private bool PlaceIsKept => _nextPlayingCheckpoint == DateTimeOffset.MaxValue;

    private void KeepPlace() => _nextPlayingCheckpoint = DateTimeOffset.MaxValue;

    /// <param name="chosen">Where the viewer went, null when the video plays on. A stopped video is at the start already, so going there chooses nothing.</param>
    private void FollowPlace(double? chosen = null)
    {
        if (PlaceIsKept && chosen is null or > 0)
        {
            _nextPlayingCheckpoint = default;
        }
    }

    /// <summary>An address stopped well before its length: the connection broke.</summary>
    private bool StreamCutOff => IsUrlSource && Engine.HasEnded && Engine.Duration > 0
        && !CompletionPolicy.IsInLastTenSeconds(Engine.Position, Engine.Duration);

    private void SaveResumeAtCurrentPosition()
    {
        if (Current is not { } current || !Engine.IsOpen || IsImage || NothingPlayedYet)
        {
            return;
        }

        var result = CompletionPolicy.SaveCurrentPosition(current, Engine.Position, Engine.Duration);
        Resume.Apply(result, ResolvedYouTubeTitle);
        Persist();
        RefreshSidebar();
        RefreshSeriesPanel();
    }

    public void RememberWindow(WindowBounds bounds)
    {
        Window.Remember(bounds);
        Persist();
    }

    public void RememberVolume()
    {
        Settings.SetVolume(_unmutedVolume, _muted);
        Persist();
    }

    public void RemoveRecentFile(string path)
    {
        if (Recent.Remove(path) > 0)
        {
            Persist();
        }
    }

    /// <summary>Also takes the 이어보기 row away: the start page names that video, and whoever empties this list does not want to read it there.</summary>
    public void ClearRecentFiles()
    {
        if (Recent.Items.Count == 0 && Resume.Continue is null)
        {
            return;
        }

        Recent.Clear();
        Resume.DismissContinue(Current?.Key);
        RefreshSidebar();
        Persist();
    }
}
