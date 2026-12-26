using VideoPlayer.Core.Playback;

namespace VideoPlayer.Core.Series;

/// <summary>What the playlist panel writes for a video: its name, how far it was watched, and the heading above the list.</summary>
public static class PlaylistText
{
    /// <summary>
    /// The file name without its extension. A name that carries SxxExx gets its episode in front, because a long name is cut at its end
    /// and the number is usually there. A number alone is not trusted: in "여행 2024" it is not an episode.
    /// </summary>
    public static string Title(string fileName)
    {
        var stem = SeriesScanner.EpisodeTitle(fileName);
        return EpisodeParser.FindEpisodeCode(stem) is { Index: > 0 } code ? $"E{code.Episode:00} · {stem}" : stem;
    }

    /// <summary>How far the video was watched, or null when it was not started.</summary>
    public static WatchedMark? Watched(ResumeEntry? saved) => saved switch
    {
        { Completed: true } => new WatchedMark(true, 100),
        { DurationSeconds: > 0, PositionSeconds: > 0 } entry
            => new WatchedMark(false, (int)Math.Clamp(entry.PositionSeconds / entry.DurationSeconds * 100, 1, 99)),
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

public sealed record WatchedMark(bool Completed, int Percent)
{
    /// <summary>In words, for a screen reader.</summary>
    public string Spoken => Completed ? "다 봄" : $"{Percent}% 봄";
}
