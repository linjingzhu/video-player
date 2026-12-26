using VideoPlayer.Core.Shell;


namespace VideoPlayer.Core.Playback;

/// <summary>Where a video's own chapters (YouTube's sections, or those in a file) stand on the seek bar, and what the pointer over it says.</summary>
public static class ChapterMarks
{
    /// <summary>Closer together than this, marks would run into one grey smear.</summary>
    public const double MinGapPx = 4;

    /// <summary>The left edge of every mark. The start of the video and anything at or past its end get none.</summary>
    public static IReadOnlyList<double> Lefts(IReadOnlyList<MediaChapter> chapters, double duration, double width, double markWidth)
    {
        var lefts = new List<double>();
        if (duration <= 0 || width <= 0)
        {
            return lefts;
        }

        foreach (var chapter in chapters.OrderBy(chapter => chapter.Start))
        {
            if (chapter.Start <= 0.5 || chapter.Start >= duration - 0.5)
            {
                continue;
            }

            var left = (chapter.Start / duration * width) - (markWidth / 2);
            if (lefts.Count == 0 || left - lefts[^1] >= MinGapPx)
            {
                lefts.Add(left);
            }
        }

        return lefts;
    }

    /// <summary>"00:03:12 · section title"; empty for a video without chapters.</summary>
    public static string Hint(IReadOnlyList<MediaChapter> chapters, double seconds)
    {
        if (chapters.Count == 0)
        {
            return "";
        }

        var time = TransportState.Format(Math.Max(0, seconds));
        var at = -1;
        for (var i = 0; i < chapters.Count; i++)
        {
            if (chapters[i].Start <= seconds && (at < 0 || chapters[i].Start >= chapters[at].Start))
            {
                at = i;
            }
        }

        return at < 0 ? time : $"{time} · {ChapterMenu.Label(chapters[at], at)}";
    }
}
