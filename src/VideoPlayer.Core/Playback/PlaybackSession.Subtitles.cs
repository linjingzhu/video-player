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
                break;
            }
        }

        SecondaryCues = LoadCues(Shell.Subtitles.SecondaryPath);
    }

    private void BindSubtitleSheet(string mediaPath)
    {
        var tracks = SubtitleLocator.FindAllTracks(mediaPath).ToList();
        if (UserSubtitlePath is { } picked
            && !tracks.Contains(picked, StringComparer.OrdinalIgnoreCase))
        {
            tracks.Add(picked);
        }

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
