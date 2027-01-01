using VideoPlayer.Core.Media;
using VideoPlayer.Core.Playback;
using VideoPlayer.Core.Safety;

namespace VideoPlayer.Core.Series;

public sealed record SeriesEpisode(
    string Path,
    long Size,
    string FileName,
    EpisodeSortKey SortKey,
    string SeasonFolder);

public sealed record SeriesSeason(string FolderPath, string Name, int SeasonNumber, IReadOnlyList<SeriesEpisode> Episodes);

public sealed record SeriesShow(string RootPath, string Name, IReadOnlyList<SeriesSeason> Seasons);

/// <summary>C v2 series scan: 작품 folder → S01/S02 seasons. Episode sort is fixed.</summary>
public static class SeriesScanner
{
    public static IReadOnlyList<SeriesEpisode> SortEpisodes(IEnumerable<SeriesEpisode> episodes)
        => episodes.OrderBy(e => e.SortKey).ToList();

    public static string SeasonLabel(int seasonNumber)
        => $"S{Math.Max(0, seasonNumber):00}";

    /// <summary>The file name without its extension, untouched. What a row leaves out of it is up to <see cref="PlaylistText"/>.</summary>
    public static string EpisodeTitle(string fileName)
        => Path.GetFileNameWithoutExtension(fileName);

    /// <summary>As the playlist says it: a check when watched to the end, else how far. A play sign here would read as "playing".</summary>
    public static string ProgressMark(ResumeEntry? saved)
        => PlaylistText.Watched(saved) switch
        {
            { Completed: true } => "✓",
            { } mark => $"{mark.Percent}%",
            _ => "-"
        };

    public static string FooterSeason(string seasonName, int episodeCount)
        => $"{seasonName} {episodeCount}화";

    public static SeriesShow Scan(string folderPath, Func<string, long>? sizeProvider = null)
    {
        var validated = PathValidator.ValidateLocalFilePath(folderPath);
        if (!validated.Success || validated.FullPath is null)
        {
            throw new InvalidOperationException(validated.Error ?? "폴더를 열 수 없습니다.");
        }

        var root = validated.FullPath;
        var rootName = FileNameSanitizer.ForDisplay(Path.GetFileName(root.TrimEnd(Path.DirectorySeparatorChar)));
        var seasons = new List<SeriesSeason>();
        var others = new List<SeriesSeason>();

        IEnumerable<string> subdirs;
        try
        {
            subdirs = Directory.Exists(root)
                ? Directory.EnumerateDirectories(root)
                : [];
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
        {
            subdirs = [];
        }

        foreach (var dir in subdirs.OrderBy(d => d, StringComparer.OrdinalIgnoreCase))
        {
            var folderName = Path.GetFileName(dir);
            var seasonNumber = EpisodeParser.ParseSeasonFolder(folderName);
            var episodes = EnumerateVideos(dir, sizeProvider, seasonNumber);
            if (episodes.Count == 0)
            {
                continue;
            }

            // Only a folder that says it is a season is called one: "인터뷰" would stand in the list as one more S01.
            var isSeason = EpisodeParser.ParseSeasonFolder(folderName, fallback: -1) >= 0;
            (isSeason ? seasons : others).Add(new SeriesSeason(
                dir,
                isSeason ? SeasonLabel(seasonNumber) : FileNameSanitizer.ForDisplay(folderName),
                seasonNumber,
                SortEpisodes(episodes)));
        }

        // Videos beside season folders are trailers and the like. When no folder is named as a season it is the other way round:
        // the episodes are here, and a folder with an opening or an interview must not hide them.
        if (seasons.Count == 0)
        {
            var rootSeasonNumber = EpisodeParser.ParseSeasonFolder(Path.GetFileName(root));
            var rootVideos = EnumerateVideos(root, sizeProvider, rootSeasonNumber);
            if (rootVideos.Count > 0)
            {
                // One folder with two seasons in it is not the first of them.
                var named = rootVideos.Select(e => EpisodeParser.FindEpisodeCode(EpisodeTitle(e.Path))?.Season).OfType<int>().Distinct().Order().ToList();
                seasons.Add(new SeriesSeason(
                    root,
                    named.Count > 1 ? $"{SeasonLabel(named[0])}–{SeasonLabel(named[^1])}" : SeasonLabel(rootSeasonNumber),
                    rootSeasonNumber,
                    SortEpisodes(rootVideos)));
            }
        }

        return new SeriesShow(root, rootName, [.. seasons.OrderBy(s => s.SeasonNumber), .. others]);
    }

    /// <summary>
    /// The videos beside one opened file, in episode order, so a file opened on its own still has a 다음 화.
    /// A folder with a single video gives a list of one (no next).
    /// </summary>
    public static IReadOnlyList<SeriesEpisode> Siblings(string filePath, Func<string, long>? sizeProvider = null)
        => Beside(filePath, sizeProvider, SupportedFormats.IsSupportedContainer);

    /// <summary>The pictures beside one opened picture, by name. Videos are not among them, and pictures are not among the videos.</summary>
    public static IReadOnlyList<SeriesEpisode> ImageSiblings(string filePath, Func<string, long>? sizeProvider = null)
        => Beside(filePath, sizeProvider, SupportedFormats.IsImage)
            .OrderBy(picture => Path.GetFileName(picture.Path), NaturalNameComparer.Instance)
            .ToList();

    private static IReadOnlyList<SeriesEpisode> Beside(string filePath, Func<string, long>? sizeProvider, Func<string?, bool> wanted)
    {
        try
        {
            var folder = Path.GetDirectoryName(Path.GetFullPath(filePath));
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder))
            {
                return [];
            }

            var season = EpisodeParser.ParseSeasonFolder(Path.GetFileName(folder));
            return SortEpisodes(EnumerateVideos(folder, sizeProvider, season, wanted));
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or ArgumentException or NotSupportedException)
        {
            return [];
        }
    }

    public static MediaIdentity? NextEpisode(IReadOnlyList<SeriesEpisode> ordered, string currentPath)
        => AdjacentEpisode(ordered, currentPath, +1);

    public static MediaIdentity? PreviousEpisode(IReadOnlyList<SeriesEpisode> ordered, string currentPath)
        => AdjacentEpisode(ordered, currentPath, -1);

    private static MediaIdentity? AdjacentEpisode(IReadOnlyList<SeriesEpisode> ordered, string currentPath, int offset)
    {
        for (var i = 0; i < ordered.Count; i++)
        {
            if (!string.Equals(ordered[i].Path, currentPath, PathValidator.PathComparison))
            {
                continue;
            }

            var target = i + offset;
            if (target < 0 || target >= ordered.Count)
            {
                return null;
            }

            var episode = ordered[target];
            return new MediaIdentity(episode.Path, episode.Size);
        }

        return null;
    }

    private static List<SeriesEpisode> EnumerateVideos(string folder, Func<string, long>? sizeProvider, int season, Func<string?, bool>? wanted = null)
    {
        wanted ??= SupportedFormats.IsSupportedContainer;
        var list = new List<SeriesEpisode>();
        IEnumerable<FileInfo> files;
        try
        {
            if (!Directory.Exists(folder))
            {
                return list;
            }

            // The listing brings each size with it. Asking per file is one more trip to a network drive for every video there.
            files = new DirectoryInfo(folder).EnumerateFiles();
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
        {
            return list;
        }

        foreach (var info in files)
        {
            var file = info.FullName;
            if (!wanted(file) || SupportedFormats.IsOutOfScopeContainer(file))
            {
                continue;
            }

            var check = PathValidator.ValidateLocalFilePath(file);
            if (!check.Success || check.FullPath is null)
            {
                continue;
            }

            if (!PathValidator.IsSameDirectory(check.FullPath, Path.Combine(folder, "placeholder.mkv")))
            {
                continue;
            }

            long size;
            try
            {
                size = sizeProvider?.Invoke(check.FullPath) ?? info.Length;
            }
            catch (IOException)
            {
                continue;
            }

            var name = Path.GetFileName(check.FullPath);
            list.Add(new SeriesEpisode(
                check.FullPath,
                size,
                FileNameSanitizer.ForDisplay(name),
                EpisodeParser.Parse(name, season),
                SeasonLabel(season)));
        }

        return list;
    }
}
