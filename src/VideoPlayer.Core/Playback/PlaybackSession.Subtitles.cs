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
    // What the viewer brought for the video that is open. It is not remembered: the next time the video starts with its own files again.
    private readonly List<string> _pickedSubtitles = [];

    /// <summary>A YouTube picture never shows subtitles in the player; every other source can, an address with a file of the viewer's.</summary>
    public bool CanShowSubtitles => Engine.IsOpen && Current is not null && !IsYouTube;

    public void OpenSubtitleSheet()
    {
        RefreshSubtitleFiles();
        CloseSheets();
        Shell.Subtitles.Open = true;
    }

    public void CloseSubtitleSheet() => Shell.Subtitles.Close();

    /// <summary>Looks again at the files beside the video, so that one added since it was opened is offered.</summary>
    public void RefreshSubtitleFiles()
    {
        if (Current is { } current)
        {
            BindSubtitleSheet(current.Path);
        }
    }

    /// <summary>
    /// Takes a subtitle file the viewer chose or dropped into the list of this video. Gives the name under which it can be selected, or null
    /// with the reason in the status line. Showing it is for the caller, because only the player knows whether it can read the file.
    /// </summary>
    public string? AddSubtitleFile(string? path)
    {
        if (Current is not { } current || !Engine.IsOpen)
        {
            Shell.Status.Fail(UiCopy.SubtitleNeedsVideo);
            return null;
        }

        if (IsYouTube)
        {
            Shell.Status.Fail(UiCopy.CaptionsNotOnYouTube);
            return null;
        }

        var picked = SubtitleLocator.AcceptUserPickedSubtitle(path);
        if (!picked.Success || picked.FullPath is not { } file)
        {
            Shell.Status.Fail(picked.Error ?? UiCopy.SubtitleUnreadable);
            return null;
        }

        if (!_pickedSubtitles.Contains(file, StringComparer.OrdinalIgnoreCase))
        {
            _pickedSubtitles.Add(file);
        }

        BindSubtitleSheet(current.Path);
        return Shell.Subtitles.AvailablePaths.First(listed => string.Equals(listed, file, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>For a file the player could not read: a row that does nothing helps nobody.</summary>
    public void ForgetSubtitleFile(string path)
    {
        if (_pickedSubtitles.RemoveAll(file => string.Equals(file, path, StringComparison.OrdinalIgnoreCase)) > 0)
        {
            RefreshSubtitleFiles();
        }
    }

    public void SelectPrimarySubtitle(string? path)
    {
        Shell.Subtitles.SelectPrimary(path);
        Cues = LoadCues(Shell.Subtitles.PrimaryPath);
        if (!Shell.Transport.CaptionsOn || Cues.Count == 0)
        {
            Shell.OverlaySubtitle = "";
        }
    }

    public void SelectSecondarySubtitle(string? path)
    {
        Shell.Subtitles.SelectSecondary(path);
        SecondaryCues = LoadCues(Shell.Subtitles.SecondaryPath);
        if (SecondaryCues.Count == 0)
        {
            Shell.OverlaySecondarySubtitle = "";
        }
    }

    private void RefreshStreamTracks()
    {
        Chapters = Engine.IsOpen
            ? UrlSkipPolicy.ChaptersForSkip(SourceKind, Engine.Chapters)
            : [];
        EmbeddedSubtitleTracks = Engine.IsOpen
            ? Engine.SubtitleTracks.Where(track => track.Embedded).ToList()
            : [];
        AudioTracks = Engine.IsOpen ? Engine.AudioTracks : [];
    }

    private void LoadSidecarSubtitles(string mediaPath)
    {
        BindSubtitleSheet(mediaPath);
        Cues = [];
        SecondaryCues = [];
        Shell.OverlaySubtitle = "";
        Shell.OverlaySecondarySubtitle = "";

        var sidecars = SubtitleLocator.FindSidecars(mediaPath);
        var preferred = SubtitleLocator.PreferPrimary(sidecars);
        var ordered = preferred is null
            ? sidecars
            : sidecars.OrderBy(path => string.Equals(path, preferred, StringComparison.OrdinalIgnoreCase) ? 0 : 1).ToList();
        foreach (var sidecar in ordered)
        {
            var parsed = SubtitleParser.ParseFile(sidecar);
            if (parsed.Cues.Count > 0)
            {
                Shell.Subtitles.SelectPrimary(sidecar);
                Cues = parsed.Cues;
                // mpv picks among the files beside a video by its own rules; the one ticked here is the one to show.
                Engine.SelectSubtitleFile(sidecar);
                break;
            }
        }

        SecondaryCues = LoadCues(Shell.Subtitles.SecondaryPath);
    }

    private void BindSubtitleSheet(string mediaPath)
    {
        var tracks = SubtitleLocator.FindAllTracks(mediaPath).ToList();
        tracks.AddRange(_pickedSubtitles.Where(file => !tracks.Contains(file, StringComparer.OrdinalIgnoreCase)));
        Shell.Subtitles.Bind(tracks, SubtitleLocator.SuggestSecondary(SourceKind, tracks));
    }

    private static IReadOnlyList<SubtitleCue> LoadCues(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return [];
        }

        var parsed = SubtitleParser.ParseFile(path);
        return parsed.Cues.Count > 0 ? parsed.Cues : [];
    }
}
