using VideoPlayer.Core.Media;
using VideoPlayer.Core.Playback;
using VideoPlayer.Core.Safety;
using VideoPlayer.Core.Shell;

namespace VideoPlayer.Core.Subtitles;

public static class SubtitleLocator
{
    public static bool AutoloadSidecars(MediaSourceKind source)
        => source == MediaSourceKind.LocalFile;

    public static bool SuggestSecondaryEnglish(MediaSourceKind source)
        => source == MediaSourceKind.LocalFile;

    public static string? SuggestSecondary(MediaSourceKind source, IReadOnlyList<string> tracks)
        => SuggestSecondaryEnglish(source) ? tracks.FirstOrDefault(IsEnglishSidecar) : null;

    public static bool IsEnglishSidecar(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return false;
        }

        var name = Path.GetFileName(path);
        return name.EndsWith(".en.srt", StringComparison.OrdinalIgnoreCase)
               || name.EndsWith(".en.smi", StringComparison.OrdinalIgnoreCase)
               || name.EndsWith(".en.sami", StringComparison.OrdinalIgnoreCase)
               || name.EndsWith(".eng.srt", StringComparison.OrdinalIgnoreCase)
               || name.EndsWith(".eng.smi", StringComparison.OrdinalIgnoreCase);
    }

    public static IReadOnlyList<string> FindSidecars(string mediaPath)
    {
        if (OpenUrlRules.IsAcceptedHttpUrl(mediaPath))
        {
            return [];
        }

        var media = PathValidator.ValidateLocalFilePath(mediaPath);
        if (!media.Success || media.FullPath is null)
        {
            return [];
        }

        var directory = Path.GetDirectoryName(media.FullPath);
        var stem = Path.GetFileNameWithoutExtension(media.FullPath);
        if (directory is null || string.IsNullOrEmpty(stem))
        {
            return [];
        }

        var found = new List<string>();
        foreach (var name in SidecarFileNames(stem))
        {
            var candidate = Path.Combine(directory, name);
            var resolved = PathValidator.ValidateLocalFilePath(candidate);
            if (!resolved.Success || resolved.FullPath is null)
            {
                continue;
            }

            if (!PathValidator.IsSameDirectory(media.FullPath, resolved.FullPath))
            {
                continue;
            }

            if (File.Exists(resolved.FullPath))
            {
                found.Add(resolved.FullPath);
            }
        }

        return found;
    }

    public static IReadOnlyList<string> SidecarFileNames(string stem)
        =>
        [
            stem + ".ko.srt",
            stem + ".srt",
            stem + ".smi"
        ];

    public static string? PreferPrimary(IReadOnlyList<string> tracks)
    {
        var ko = tracks.FirstOrDefault(path => path.EndsWith(".ko.srt", StringComparison.OrdinalIgnoreCase));
        if (ko is not null)
        {
            return ko;
        }

        return tracks.FirstOrDefault(path => !IsEnglishSidecar(path));
    }

    public static IReadOnlyList<string> FindAllTracks(string mediaPath)
    {
        var found = new List<string>(FindSidecars(mediaPath));
        foreach (var extra in EnumerateLanguageSidecars(mediaPath))
        {
            if (!found.Contains(extra, StringComparer.OrdinalIgnoreCase))
            {
                found.Add(extra);
            }
        }

        return found;
    }

    public static string? SuggestSecondary(IReadOnlyList<string> tracks)
        => tracks.FirstOrDefault(IsEnglishSidecar);

    private static IReadOnlyList<string> EnumerateLanguageSidecars(string mediaPath)
    {
        var media = PathValidator.ValidateLocalFilePath(mediaPath);
        if (!media.Success || media.FullPath is null)
        {
            return [];
        }

        var directory = Path.GetDirectoryName(media.FullPath);
        var stem = Path.GetFileNameWithoutExtension(media.FullPath);
        if (directory is null || string.IsNullOrEmpty(stem) || !Directory.Exists(directory))
        {
            return [];
        }

        IEnumerable<string> files;
        try
        {
            files = Directory.EnumerateFiles(directory);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return [];
        }

        var found = new List<string>();
        foreach (var file in files)
        {
            var name = Path.GetFileName(file);
            if (!IsLanguageSidecar(stem, name))
            {
                continue;
            }

            var resolved = PathValidator.ValidateLocalFilePath(file);
            if (!resolved.Success || resolved.FullPath is null)
            {
                continue;
            }

            if (!PathValidator.IsSameDirectory(media.FullPath, resolved.FullPath))
            {
                continue;
            }

            found.Add(resolved.FullPath);
        }

        return found;
    }

    private static bool IsLanguageSidecar(string stem, string fileName)
    {
        if (!fileName.StartsWith(stem + ".", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (!SupportedFormats.IsSubtitleFile(fileName))
        {
            return false;
        }

        var rest = fileName[(stem.Length + 1)..];
        var tag = Path.GetFileNameWithoutExtension(rest);
        return tag.Length is > 0 and <= 8 && tag.All(ch => char.IsLetterOrDigit(ch) || ch == '-');
    }

    /// <summary>
    /// A subtitle file the viewer chose or dropped. The automatic lookup above takes only the names of the video beside it; what somebody
    /// picks by hand may have any name and lie in any folder of this PC.
    /// </summary>
    public static ValidationResult AcceptUserPickedSubtitle(string? subtitlePath)
    {
        var picked = PathValidator.ValidateLocalFilePath(subtitlePath);
        if (!picked.Success)
        {
            return picked;
        }

        if (!SupportedFormats.IsSubtitleFile(picked.FullPath))
        {
            return ValidationResult.Fail(UiCopy.SubtitleKinds);
        }

        return File.Exists(picked.FullPath) ? picked : ValidationResult.Fail(UiCopy.SubtitleFileMissing);
    }
}
