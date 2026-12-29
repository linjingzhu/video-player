using VideoPlayer.Core.Playback;
using VideoPlayer.Core.Safety;
using VideoPlayer.Core.Shell;

namespace VideoPlayer.Core.Subtitles;

/// <param name="TrackId">The track inside the video that this row stands for; null for 꺼짐 and for a file.</param>
public sealed record SubtitleTrackRow(string Label, string? Path, bool Selected, bool Suggested, int? TrackId = null)
{
    private const int TwoLinesOfTheSheet = 44;

    /// <summary>The label for the sheet's narrow row. A long name loses its middle: the end (.ko, .en) is what tells the files of one video apart.</summary>
    public string ShortLabel => PathDisplay.Shorten(Label, TwoLinesOfTheSheet);
}

public sealed class SubtitleSheetState
{
    public bool Open { get; set; }
    public string? PrimaryPath { get; set; }
    public string? SecondaryPath { get; set; }
    public string? SuggestedSecondaryPath { get; set; }
    public List<string> AvailablePaths { get; } = [];

    public string Title { get; } = UiCopy.Subtitles;
    public string SecondaryHeading { get; } = UiCopy.SecondarySubtitles;
    public string PrimaryHeading { get; } = UiCopy.PrimarySubtitles;
    public string OffLabel { get; } = UiCopy.SubtitleOff;
    public string PanelColor { get; } = SkinA.Panel;
    public string BackgroundColor { get; } = SkinA.Background;
    public string AccentColor { get; } = SkinA.Accent;
    public int PanelRadius { get; } = SkinA.RadiusPanel;
    public bool CcOpensSheet { get; } = false;
    public bool CcNeverOpensSheet { get; } = true;
    public bool OpensFromViewMenuOnly { get; } = true;
    public bool CcHasLongPress { get; } = false;
    public bool HasDelaySheet { get; } = false;
    public bool SecondaryNeverAutoOn { get; } = true;
    public bool PrimaryIsBottom { get; } = true;
    public bool SecondaryIsTop { get; } = true;

    public IReadOnlyList<SubtitleTrackRow> SecondaryRows => RowsFor(SecondaryPath, suggestEnglish: true);

    public IReadOnlyList<SubtitleTrackRow> PrimaryRows => RowsFor(PrimaryPath, suggestEnglish: false);

    /// <summary>
    /// What the sheet lists for one slot: 꺼짐, the files, then the tracks inside the video. The tick follows <paramref name="showing"/>,
    /// the track the player has in that slot, because a track inside the video shows without any file being chosen.
    /// </summary>
    public IReadOnlyList<SubtitleTrackRow> Rows(bool secondary, IReadOnlyList<MediaSubtitleTrack> embedded, int? showing)
    {
        var fromVideo = embedded.Any(track => track.Id == showing);
        var rows = (secondary ? SecondaryRows : PrimaryRows)
            .Select(row => row with
            {
                Selected = row.Path is null ? showing is null : row.Selected && showing is not null && !fromVideo
            })
            .ToList();
        rows.AddRange(embedded.Select(track => new SubtitleTrackRow(EmbeddedLabel(track), null, track.Id == showing, false, track.Id)));
        return rows;
    }

    public static string EmbeddedLabel(MediaSubtitleTrack track)
    {
        var parts = new[] { AudioTrackMenu.LanguageName(track.Language), track.Title?.Trim() };
        var description = string.Join(" · ", parts.Where(part => !string.IsNullOrEmpty(part)));
        return $"내장 {track.Id}: {(description.Length == 0 ? "언어 정보 없음" : description)}";
    }

    /// <summary>What a screen reader says for a row; the row itself shows its list and its tick only by place and picture.</summary>
    public static string SpokenName(SubtitleTrackRow row, bool secondary)
        => UiCopy.Choice($"{(secondary ? "보조 자막" : "주 자막")} · {row.Label}", row.Selected);

    public void Close() => Open = false;

    public void Bind(IReadOnlyList<string> paths, string? suggestedSecondary)
    {
        AvailablePaths.Clear();
        foreach (var path in paths)
        {
            if (!string.IsNullOrWhiteSpace(path) && !AvailablePaths.Contains(path, StringComparer.OrdinalIgnoreCase))
            {
                AvailablePaths.Add(path);
            }
        }

        SuggestedSecondaryPath = suggestedSecondary;
        if (PrimaryPath is not null && !AvailablePaths.Contains(PrimaryPath, StringComparer.OrdinalIgnoreCase))
        {
            PrimaryPath = null;
        }

        if (SecondaryPath is not null && !AvailablePaths.Contains(SecondaryPath, StringComparer.OrdinalIgnoreCase))
        {
            SecondaryPath = null;
        }
    }

    public void SelectPrimary(string? path)
        => PrimaryPath = NormalizeSelection(path);

    public void SelectSecondary(string? path)
        => SecondaryPath = NormalizeSelection(path);

    private string? NormalizeSelection(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return null;
        }

        return AvailablePaths.FirstOrDefault(item => string.Equals(item, path, StringComparison.OrdinalIgnoreCase));
    }

    private IReadOnlyList<SubtitleTrackRow> RowsFor(string? selected, bool suggestEnglish)
    {
        var rows = new List<SubtitleTrackRow>
        {
            new(OffLabel, null, selected is null, false)
        };

        IEnumerable<string> ordered = AvailablePaths;
        if (suggestEnglish && SuggestedSecondaryPath is { } hint)
        {
            ordered = AvailablePaths
                .OrderBy(path => string.Equals(path, hint, StringComparison.OrdinalIgnoreCase) ? 0 : 1)
                .ThenBy(path => Path.GetFileName(path), StringComparer.OrdinalIgnoreCase);
        }

        foreach (var path in ordered)
        {
            rows.Add(new SubtitleTrackRow(
                FileNameSanitizer.ForDisplay(Path.GetFileName(path)),
                path,
                selected is not null && string.Equals(path, selected, StringComparison.OrdinalIgnoreCase),
                suggestEnglish && SuggestedSecondaryPath is not null
                    && string.Equals(path, SuggestedSecondaryPath, StringComparison.OrdinalIgnoreCase)));
        }

        return rows;
    }
}
