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
        if (Current is not { } current || !Engine.IsOpen)
        {
            return;
        }

        var result = CompletionPolicy.Checkpoint(current, Engine.Position, Engine.Duration);
        Resume.Apply(result, ResolvedYouTubeTitle);
        Persist();
        RefreshSidebar();
        RefreshSeriesPanel();
        _ = reason;
    }

    private void SaveResumeAtCurrentPosition()
    {
        if (Current is not { } current || !Engine.IsOpen)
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

    public void ClearRecentFiles()
    {
        if (Recent.Items.Count == 0)
        {
            return;
        }

        Recent.Clear();
        Persist();
    }
}
