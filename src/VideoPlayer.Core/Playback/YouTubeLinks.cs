using System.Text.RegularExpressions;

namespace VideoPlayer.Core.Playback;

/// <summary>Video ids and playlist-only links found in pasted text, in the order they first appear.</summary>
public sealed record YouTubeLinkScan(IReadOnlyList<string> VideoIds, IReadOnlyList<string> PlaylistUrls)
{
    public bool IsEmpty => VideoIds.Count == 0 && PlaylistUrls.Count == 0;
}

public static class YouTubeLinks
{
    private const string TrailingPunctuation = ".,);]\"'";

    private static readonly Regex LinkPattern = new(
        "(?:https?://)?(?:(?:www|m|music)\\.)?(?:youtube(?:-nocookie)?\\.com|youtu\\.be)/[^\\s<>\"']+",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        TimeSpan.FromSeconds(1));

    /// <summary>
    /// A link that names a video is that one video, even with a list= part. A link that only names a playlist
    /// is returned for expansion. Other hosts and text are ignored.
    /// </summary>
    public static YouTubeLinkScan Scan(string? text)
    {
        var ids = new List<string>();
        var playlists = new List<string>();
        if (string.IsNullOrWhiteSpace(text))
        {
            return new YouTubeLinkScan(ids, playlists);
        }

        var seenIds = new HashSet<string>(StringComparer.Ordinal);
        var seenPlaylists = new HashSet<string>(StringComparer.Ordinal);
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
                if (seenIds.Add(id))
                {
                    ids.Add(id);
                }

                continue;
            }

            if (YouTubeUrl.TryGetPlaylistId(url) is { } playlistId && seenPlaylists.Add(playlistId))
            {
                playlists.Add(url);
            }
        }

        return new YouTubeLinkScan(ids, playlists);
    }
}
