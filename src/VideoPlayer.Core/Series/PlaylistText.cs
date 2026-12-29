using System.Text.RegularExpressions;
using VideoPlayer.Core.Playback;
using VideoPlayer.Core.Shell;

namespace VideoPlayer.Core.Series;

/// <summary>What the playlist panel and the series page write for a video: its name, how far it was watched, and the heading above the list.</summary>
public static partial class PlaylistText
{
    public const string RemovedNotice = "재생목록에서 제거했습니다.";
    public const string ClearedNotice = "재생목록을 비웠습니다.";

    // What may stand between the code and the names around it: "[E03] 제목", "쇼 - S01E03 - 제목".
    private static readonly char[] AfterCode = [' ', '.', '_', '-', '–', '—', '·', ']', ')', '}', '】', '」'];
    private static readonly char[] BeforeCode = [' ', '.', '_', '-', '–', '—', '·', '[', '(', '{', '【', '「'];

    /// <summary>How a file was recorded ("1080p.WEB-DL.x264"). What starts with it is not the title of an episode.</summary>
    [GeneratedRegex(@"(?<![\p{L}\d])(?:\d{3,4}[pi]|[48]K|[FQU]?HD|[hx]\.?26[45]|HEVC|HDTV|(?-i:WEB)|WEB-?(?:DL|Rip)|Blu-?Ray|(?:BD|HD|DVD)Rip)(?![\p{L}\d])", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex RecordingLabelRegex();

    /// <summary>
    /// The file name without its extension. A name that carries SxxExx gets its episode in front, because a long name is cut at its end
    /// and the number is usually there. A number alone is not trusted: in "여행 2024" it is not an episode.
    /// </summary>
    public static string Title(string fileName) => WholeName(SeriesScanner.EpisodeTitle(fileName));

    private static string WholeName(string stem)
        => EpisodeParser.FindEpisodeCode(stem) is { Season: not null, Index: > 0 } code ? $"E{code.Episode:00} · {stem}" : stem;

    /// <summary>
    /// A row in a list of episodes: "E02 · 두 번째 이야기". The show's name and the code stand in every row and push the part that differs
    /// out of sight, so they are left out; the tooltip has the whole name. A name that does not say its episode is shown as it is.
    /// </summary>
    /// <param name="list">What the other rows of the list ask for, see <see cref="NamesOf"/>.</param>
    public static string EpisodeRow(string fileName, RowNames list = default) => Row(SeriesScanner.EpisodeTitle(fileName), list);

    private static string Row(string stem, RowNames list)
        => !list.Whole && EpisodeParser.FindEpisodeCode(stem) is { } code && OwnName(stem, code) is { } name
            ? $"{(list.Seasons ? SeasonOf(code) : "")}E{code.Episode:00} · {name}"
            : WholeName(stem);

    /// <summary>The same name without the number, for a table that has the number in a column of its own.</summary>
    /// <param name="list">As in <see cref="EpisodeRow"/>.</param>
    public static string EpisodeName(string fileName, RowNames list = default)
    {
        var stem = SeriesScanner.EpisodeTitle(fileName);
        return !list.Whole && EpisodeParser.FindEpisodeCode(stem) is { } code && OwnName(stem, code) is { } name ? name : stem;
    }

    /// <summary>The number for that column: "E02", in a list of several seasons "S01E02", and "-" for a name without one.</summary>
    public static string EpisodeNumber(SeriesEpisode episode, RowNames list)
        => (list.Seasons ? SeasonOf(EpisodeParser.FindEpisodeCode(SeriesScanner.EpisodeTitle(episode.Path))) : "") + EpisodeParser.EpisodeLabel(episode.SortKey);

    private static string SeasonOf(EpisodeCode? code) => code?.Season is { } season ? SeriesScanner.SeasonLabel(season) : "";

    /// <summary>What follows the code, or what stands before it when nothing with a name in it follows. Null when the name is only a code.</summary>
    private static string? OwnName(string stem, EpisodeCode code)
    {
        // "제3회 …" and "E3 2019 …" begin with their number already, and it may belong to the title.
        if (code is { Index: 0, Season: null })
        {
            return null;
        }

        var after = stem[(code.Index + code.Length)..].TrimStart(AfterCode);
        var label = RecordingLabelRegex().Match(after);
        if ((label.Success ? after[..label.Index] : after).Any(char.IsLetter))
        {
            return after;
        }

        var before = stem[..code.Index].TrimEnd(BeforeCode);
        return before.Length > 0 ? before : null;
    }

    /// <summary>
    /// What the rows of one list have to say so that no two of them read the same: which season, where the files belong to more than one,
    /// and the whole name, where they belong to more than one show or an episode is there twice ("1080p" and "720p").
    /// </summary>
    public static RowNames NamesOf(IEnumerable<string> fileNames)
    {
        // Two files that differ in nothing but the extension read the same in any case.
        var stems = fileNames.Select(SeriesScanner.EpisodeTitle).Distinct().ToList();
        var seasons = Several(stems.Select(stem => SeasonOf(EpisodeParser.FindEpisodeCode(stem))));
        var shows = Several(stems.Select(stem => EpisodeParser.FindEpisodeCode(stem) is { } code
            ? string.Concat(stem[..code.Index].Where(char.IsLetterOrDigit)).ToUpperInvariant()
            : ""));
        var different = stems.Select(stem => Row(stem, new RowNames(Whole: false, seasons))).Distinct().Count();
        return new RowNames(shows || different < stems.Count, seasons);
    }

    private static bool Several(IEnumerable<string> values) => values.Where(value => value.Length > 0).Distinct().Skip(1).Any();

    /// <summary>A row of the series page in words, for a screen reader.</summary>
    public static string Spoken(SeriesListItem item)
    {
        var name = item.Episode == "-" ? item.Title : $"{item.Episode} · {item.Title}";
        return item.Kind == "episode-current" ? $"{UiCopy.NowPlaying} · {name}" : name;
    }

    /// <summary>The mark in the 진행 column in words (see <see cref="SeriesScanner.ProgressMark"/>).</summary>
    public static string SpokenProgress(string mark) => mark switch
    {
        "✓" => "다 봄",
        "-" => "안 봄",
        _ => $"{mark} 봄"
    };

    /// <summary>
    /// How far the video was watched, or null when it was not started. The nearest percent: cut off, 58 of 100 seconds would read 57 %.
    /// A video that was started is never at 0, and only a finished one is done.
    /// </summary>
    public static WatchedMark? Watched(ResumeEntry? saved) => saved switch
    {
        { Completed: true } => new WatchedMark(true, 100),
        { DurationSeconds: > 0, PositionSeconds: > 0 } entry
            => new WatchedMark(false, (int)Math.Clamp(Math.Round(entry.PositionSeconds / entry.DurationSeconds * 100, MidpointRounding.AwayFromZero), 1, 99)),
        _ => null
    };

    /// <summary>The show's name, with the season when the episodes sit in a season folder of their own.</summary>
    public static string SeasonHeading(SeriesShow show, SeriesSeason season)
        => string.Equals(show.RootPath, season.FolderPath, Safety.PathValidator.PathComparison)
            ? FolderHeading(show.RootPath)
            : $"{show.Name} · {season.Name}";

    /// <summary>The folder's name; a folder that is only a season ("S01", "시즌 1") is named after the show above it.</summary>
    public static string FolderHeading(string folder)
    {
        var name = Path.GetFileName(folder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        var parent = Path.GetFileName(Path.GetDirectoryName(folder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)));
        return EpisodeParser.ParseSeasonFolder(name, fallback: -1) >= 0 && !string.IsNullOrEmpty(parent)
            ? $"{parent} · {name}"
            : name;
    }
}

/// <summary>See <see cref="PlaylistText.NamesOf"/>.</summary>
/// <param name="Whole">The file names stay whole.</param>
/// <param name="Seasons">The number says which season: "S02E01".</param>
public readonly record struct RowNames(bool Whole, bool Seasons);

public sealed record WatchedMark(bool Completed, int Percent)
{
    /// <summary>In words, for a screen reader.</summary>
    public string Spoken => Completed ? "다 봄" : $"{Percent}% 봄";
}
