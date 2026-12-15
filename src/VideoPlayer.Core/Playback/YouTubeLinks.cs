using System.Text.RegularExpressions;

namespace VideoPlayer.Core.Playback;

/// <summary>One link found in pasted text: either a video id or a playlist-only link.</summary>
public sealed record YouTubeLinkEntry(string? VideoId, string? PlaylistUrl);

/// <summary>The links found in pasted text, in the order they first appear.</summary>
public sealed record YouTubeLinkScan(IReadOnlyList<YouTubeLinkEntry> Entries)
{
    public IReadOnlyList<string> VideoIds => Entries.Where(entry => entry.VideoId is not null).Select(entry => entry.VideoId!).ToList();

    public IReadOnlyList<string> PlaylistUrls => Entries.Where(entry => entry.PlaylistUrl is not null).Select(entry => entry.PlaylistUrl!).ToList();

    public bool IsEmpty => Entries.Count == 0;
}

public static class YouTubeLinks
{
    private const string TrailingPunctuation = ".,);]!?:;\"'";

    private static readonly Regex LinkPattern = new(
        "(?<![A-Za-z0-9.\\-])(?:https?://)?(?:(?:www|m|music)\\.)?(?:youtube(?:-nocookie)?\\.com|youtu\\.be)/[^\\s<>\"']+",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        TimeSpan.FromSeconds(1));

    /// <summary>
    /// A link that names a video is that one video, even with a list= part. A link that only names a playlist
    /// is returned for expansion. Other hosts and text are ignored.
    /// </summary>
    public static YouTubeLinkScan Scan(string? text)
    {
        var entries = new List<YouTubeLinkEntry>();
        if (string.IsNullOrWhiteSpace(text))
        {
            return new YouTubeLinkScan(entries);
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        try
        {
            foreach (Match match in LinkPattern.Matches(text))
            {
                var raw = match.Value.TrimEnd(TrailingPunctuation.ToCharArray());
                if (raw.Length == 0)
                {
                    continue;
                }

                var url = raw.Contains("://", StringComparison.Ordinal) ? raw : "https://" + raw;
                if (YouTubeUrl.TryGetVideoId(url) is { } id)
                {
                    if (seen.Add("v:" + id))
                    {
                        entries.Add(new YouTubeLinkEntry(id, null));
                    }

                    continue;
                }

                if (YouTubeUrl.TryGetPlaylistId(url) is { } playlistId && seen.Add("l:" + playlistId))
                {
                    entries.Add(new YouTubeLinkEntry(null, url));
                }
            }
        }
        catch (RegexMatchTimeoutException)
        {
        }

        return new YouTubeLinkScan(entries);
    }
}
