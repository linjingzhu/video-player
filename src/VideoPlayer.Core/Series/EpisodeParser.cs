using System.Text.RegularExpressions;
using VideoPlayer.Core.Safety;

namespace VideoPlayer.Core.Series;

public sealed record EpisodeSortKey(int Season, int Episode, string FileName)
    : IComparable<EpisodeSortKey>
{
    public int CompareTo(EpisodeSortKey? other)
    {
        if (other is null)
        {
            return 1;
        }

        var season = Season.CompareTo(other.Season);
        if (season != 0)
        {
            return season;
        }

        var episode = Episode.CompareTo(other.Episode);
        if (episode != 0)
        {
            return episode;
        }

        return CompareNatural(FileName, other.FileName);
    }

    /// <summary>Compares names with their numbers as numbers, so "2" stands before "10".</summary>
    public static int CompareNatural(string left, string right)
    {
        int i = 0, j = 0;
        while (i < left.Length && j < right.Length)
        {
            if (char.IsAsciiDigit(left[i]) && char.IsAsciiDigit(right[j]))
            {
                var a = Digits(left, ref i);
                var b = Digits(right, ref j);
                var number = a.Length != b.Length ? a.Length.CompareTo(b.Length) : string.CompareOrdinal(a, b);
                if (number != 0)
                {
                    return number;
                }

                continue;
            }

            var letter = char.ToUpperInvariant(left[i++]).CompareTo(char.ToUpperInvariant(right[j++]));
            if (letter != 0)
            {
                return letter;
            }
        }

        var rest = (left.Length - i).CompareTo(right.Length - j);
        return rest != 0 ? rest : string.Compare(left, right, StringComparison.OrdinalIgnoreCase);
    }

    private static string Digits(string text, ref int at)
    {
        var from = at;
        while (at < text.Length && char.IsAsciiDigit(text[at]))
        {
            at++;
        }

        return text[from..at].TrimStart('0');
    }
}

/// <summary>The part of a name that says which episode it is; the season only for SxxExx.</summary>
public readonly record struct EpisodeCode(int Index, int Length, int Episode, int? Season);

public static partial class EpisodeParser
{
    [GeneratedRegex(@"[Ss](?<season>\d{1,2})[Ee](?<episode>\d{1,4})", RegexOptions.CultureInvariant)]
    private static partial Regex SeasonEpisodeRegex();

    /// <summary>A number that says it is an episode: "12화", "제3회", "1회차", "EP07", "E07". It wins over a year or a number in the title ("응답하라 1988 3화").</summary>
    [GeneratedRegex(@"(?:(?<!\p{L})제\s*)?(?<!\d)(?<episode>\d{1,4})\s*(?:화(?!질)|회차?)|(?<![A-Za-z])(?:E|(?:EP|Episode)[ ._-]*)(?<episode>\d{1,4})(?!\d)", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex MarkedEpisodeRegex();

    [GeneratedRegex(@"(?:^|[^\d])(?<episode>\d{1,4})(?:[^\d]|$)", RegexOptions.CultureInvariant)]
    private static partial Regex NumericRegex();

    [GeneratedRegex(@"^(?:[Ss](?:eason)?\s*)?(?<season>\d{1,2})$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex SeasonFolderRegex();

    [GeneratedRegex(@"시즌\s*(?<season>\d{1,2})", RegexOptions.CultureInvariant)]
    private static partial Regex KoreanSeasonRegex();

    public static EpisodeSortKey Parse(string fileName, int fallbackSeason = 1)
    {
        var safeName = FileNameSanitizer.ForDisplay(Path.GetFileName(fileName));
        var match = SeasonEpisodeRegex().Match(fileName);
        if (match.Success
            && int.TryParse(match.Groups["season"].Value, out var season)
            && int.TryParse(match.Groups["episode"].Value, out var episode))
        {
            return new EpisodeSortKey(season, episode, safeName);
        }

        var stem = Path.GetFileNameWithoutExtension(fileName);
        var marked = MarkedEpisodeRegex().Match(stem);
        var numeric = marked.Success ? marked : NumericRegex().Match(stem);
        if (numeric.Success && int.TryParse(numeric.Groups["episode"].Value, out var onlyEpisode))
        {
            return new EpisodeSortKey(fallbackSeason, onlyEpisode, safeName);
        }

        return new EpisodeSortKey(fallbackSeason, int.MaxValue, safeName);
    }

    public static int ParseSeasonFolder(string folderName, int fallback = 1)
    {
        var name = Path.GetFileName(folderName.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        if (string.IsNullOrWhiteSpace(name))
        {
            return fallback;
        }

        var korean = KoreanSeasonRegex().Match(name);
        if (korean.Success && int.TryParse(korean.Groups["season"].Value, out var k))
        {
            return k;
        }

        var ascii = SeasonFolderRegex().Match(name);
        if (ascii.Success && int.TryParse(ascii.Groups["season"].Value, out var s))
        {
            return s;
        }

        return fallback;
    }

    /// <summary>
    /// Where a name says which episode it is, or null when it does not: SxxExx, else a marked number ("12화", "제3회", "EP07") that stands
    /// on its own. One that runs into a word ("9회말") belongs to the title, and a number alone ("여행 2024") says nothing.
    /// </summary>
    public static EpisodeCode? FindEpisodeCode(string name)
    {
        var match = SeasonEpisodeRegex().Match(name);
        int? season = match.Success && int.TryParse(match.Groups["season"].Value, out var number) ? number : null;
        if (!match.Success)
        {
            match = MarkedEpisodeRegex().Match(name);
            var end = match.Index + match.Length;
            if (!match.Success || (end < name.Length && char.IsLetterOrDigit(name[end])))
            {
                return null;
            }
        }

        return int.TryParse(match.Groups["episode"].Value, out var episode)
            ? new EpisodeCode(match.Index, match.Length, episode, season)
            : null;
    }

    public static string EpisodeLabel(EpisodeSortKey key)
        => key.Episode == int.MaxValue ? "-" : $"E{key.Episode:00}";

    public static string TitleFromFileName(string fileName)
    {
        var stem = Path.GetFileNameWithoutExtension(fileName);
        var withoutCodes = SeasonEpisodeRegex().Replace(stem, " ");
        var cleaned = withoutCodes.Replace('.', ' ').Replace('_', ' ');
        cleaned = Regex.Replace(cleaned, @"\s+", " ").Trim(' ', '-', '.');
        return string.IsNullOrWhiteSpace(cleaned)
            ? FileNameSanitizer.ForDisplay(stem)
            : FileNameSanitizer.ForDisplay(cleaned);
    }
}
