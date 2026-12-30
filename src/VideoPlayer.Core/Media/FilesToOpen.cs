namespace VideoPlayer.Core.Media;

/// <summary>What a drop, the open dialog or the command line brought: videos and folders to open, and the subtitle files that go with them.</summary>
public sealed record FilesToOpen(IReadOnlyList<string> Media, IReadOnlyList<string> Subtitles)
{
    public static FilesToOpen From(IEnumerable<string> paths)
    {
        var all = paths.ToList();
        var subtitles = all.Where(static path => SupportedFormats.IsSubtitleFile(path) && !Directory.Exists(path)).ToList();
        var media = all.Except(subtitles).ToList();
        // Which of several videos a file with another name belongs to nobody can tell. Each of them finds the files that carry its own name by itself.
        return new FilesToOpen(media, media.Count(SupportedFormats.IsSupportedContainer) > 1 ? [] : subtitles);
    }
}
