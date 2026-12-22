using VideoPlayer.Core.Shell;

namespace VideoPlayer.Core.Playback;

/// <summary>
/// YouTube watch URLs streamed through libmpv's ytdl hook. The resume identity is the
/// 11-character video id so youtu.be, shorts, and a watch URL with list= share one position.
/// </summary>
public static class YouTubeUrl
{
    public static bool IsYouTube(string? url) => TryGetVideoId(url) is not null;

    public static string? TryGetVideoId(string? url)
    {
        if (!TryCreateHttp(url, out var uri))
        {
            return null;
        }

        var host = uri.IdnHost;
        if (IsHost(host, "youtu.be") || IsHost(host, "www.youtu.be"))
        {
            return IdFromSegment(uri.AbsolutePath, index: 0);
        }

        if (!IsYouTubeHost(host))
        {
            return null;
        }

        if (IsWatchPath(uri.AbsolutePath))
        {
            return NormalizeId(QueryValue(uri, "v"));
        }

        return IdFromSingleVideoPath(uri.AbsolutePath);
    }

    public static string? TryGetPlaylistId(string? url)
    {
        if (!TryCreateHttp(url, out var uri) || (!IsYouTubeHost(uri.IdnHost) && !IsShortLinkHost(uri.IdnHost)))
        {
            return null;
        }

        return NormalizePlaylistId(QueryValue(uri, "list"));
    }

    public static string WatchUrl(string videoId) => "https://www.youtube.com/watch?v=" + videoId;

    private static bool TryCreateHttp(string? url, out Uri uri)
    {
        uri = null!;
        if (string.IsNullOrWhiteSpace(url) || !Uri.TryCreate(url.Trim(), UriKind.Absolute, out var parsed))
        {
            return false;
        }

        if (!parsed.Scheme.Equals(Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
            && !parsed.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        uri = parsed;
        return true;
    }

    private static bool IsShortLinkHost(string host)
        => IsHost(host, "youtu.be") || IsHost(host, "www.youtu.be");

    private static bool IsYouTubeHost(string host)
        => IsHost(host, "youtube.com")
           || IsHost(host, "www.youtube.com")
           || IsHost(host, "m.youtube.com")
           || IsHost(host, "music.youtube.com")
           || IsHost(host, "youtube-nocookie.com")
           || IsHost(host, "www.youtube-nocookie.com");

    private static bool IsHost(string host, string expected)
        => host.Equals(expected, StringComparison.OrdinalIgnoreCase);

    private static bool IsWatchPath(string absolutePath)
        => absolutePath.TrimEnd('/').Equals("/watch", StringComparison.OrdinalIgnoreCase);

    private static string? IdFromSegment(string absolutePath, int index, string? folder = null)
    {
        var parts = absolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (folder is not null)
        {
            if (parts.Length < 2 || !parts[0].Equals(folder, StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }
        }

        return index >= 0 && index < parts.Length ? NormalizeId(parts[index]) : null;
    }

    private static string? IdFromSingleVideoPath(string absolutePath)
    {
        var parts = absolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 2)
        {
            return null;
        }

        var folder = parts[0];
        var known = folder.Equals("shorts", StringComparison.OrdinalIgnoreCase)
                    || folder.Equals("embed", StringComparison.OrdinalIgnoreCase)
                    || folder.Equals("live", StringComparison.OrdinalIgnoreCase)
                    || folder.Equals("v", StringComparison.OrdinalIgnoreCase)
                    || folder.Equals("e", StringComparison.OrdinalIgnoreCase);
        return known ? NormalizeId(parts[1]) : null;
    }

    private static string? QueryValue(Uri uri, string key)
    {
        var query = uri.Query;
        if (query.StartsWith('?'))
        {
            query = query[1..];
        }

        foreach (var part in query.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var split = part.IndexOf('=');
            var name = split >= 0 ? part[..split] : part;
            if (!name.Equals(key, StringComparison.Ordinal))
            {
                continue;
            }

            var raw = split >= 0 ? part[(split + 1)..] : "";
            return Uri.UnescapeDataString(raw.Replace('+', ' '));
        }

        return null;
    }

    private static string? NormalizeId(string? value)
    {
        if (string.IsNullOrEmpty(value) || value.Length != 11)
        {
            return null;
        }

        foreach (var character in value)
        {
            var ok = character is (>= 'A' and <= 'Z') or (>= 'a' and <= 'z') or (>= '0' and <= '9') or '_' or '-';
            if (!ok)
            {
                return null;
            }
        }

        return value;
    }

    private static string? NormalizePlaylistId(string? value)
    {
        if (string.IsNullOrEmpty(value) || value.Length is < 2 or > 80)
        {
            return null;
        }

        foreach (var character in value)
        {
            var ok = character is (>= 'A' and <= 'Z') or (>= 'a' and <= 'z') or (>= '0' and <= '9') or '_' or '-';
            if (!ok)
            {
                return null;
            }
        }

        return value;
    }
}

/// <summary>
/// Window and caption title while a YouTube item is open. Loading text stays out of the status slot.
/// </summary>
public static class YouTubeTitle
{
    public static string Display(string? mediaTitle, string url)
    {
        if (!IsResolved(mediaTitle, url))
        {
            return UiCopy.YouTubeLoadingTitle;
        }

        return mediaTitle!.Trim();
    }

    /// <summary>
    /// The title to keep when mpv reports a new media-title for a YouTube link. Once the real title has arrived, a later
    /// placeholder (the address, its last segment or the video id, as after a stream reload) does not replace it.
    /// </summary>
    public static string? Keep(string? current, string? incoming, string url)
    {
        if (string.IsNullOrWhiteSpace(incoming))
        {
            return current;
        }

        return IsResolved(current, url) && !IsResolved(incoming, url) ? current : incoming;
    }

    public static bool IsResolved(string? mediaTitle, string url)
    {
        if (string.IsNullOrWhiteSpace(mediaTitle))
        {
            return false;
        }

        var title = mediaTitle.Trim();
        if (title.Equals(UiCopy.YouTubeLoadingTitle, StringComparison.Ordinal))
        {
            return false;
        }

        if (title.Equals(url, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (YouTubeUrl.TryGetVideoId(url) is { } id && title.Equals(id, StringComparison.Ordinal))
        {
            return false;
        }

        // Until ytdl_hook answers, mpv's media-title is the last segment of the address ("watch?v=…", "shorts/…" tail).
        // mpv shows it with the %-escapes decoded, and the address may have been opened with other parameters.
        var slash = url.TrimEnd('/').LastIndexOf('/');
        if (slash >= 0 && Uri.UnescapeDataString(title).Equals(Uri.UnescapeDataString(url.TrimEnd('/')[(slash + 1)..]), StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (title.StartsWith("watch?", StringComparison.OrdinalIgnoreCase)
            && YouTubeUrl.TryGetVideoId(url) is { } watched && title.Contains(watched, StringComparison.Ordinal))
        {
            return false;
        }

        if (Uri.TryCreate(title, UriKind.Absolute, out var uri)
            && (uri.Scheme.Equals(Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
                || uri.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)))
        {
            return false;
        }

        return true;
    }
}

/// <summary>
/// libmpv ytdl_hook options. no-playlist keeps a watch URL that also has list= on the single v= video.
/// Cookie and credential options are never included.
/// </summary>
public static class YouTubeMpvOptions
{
    /// <summary>
    /// yt-dlp's own order, up to 2160p, but with VP9 ahead of AV1 when size, frame rate and HDR are the same.
    /// </summary>
    public const string Vp9FirstSort = "res:2160,fps,hdr:12,vcodec:vp9.2";

    /// <summary>
    /// yt-dlp prefers AV1. A GPU that decodes VP9 but not AV1 would leave a 4K video to the CPU, so ask for VP9 there.
    /// </summary>
    public static bool PreferVp9(bool gpuDecodesAv1, bool gpuDecodesVp9) => gpuDecodesVp9 && !gpuDecodesAv1;

    public static IReadOnlyList<(string Name, string Value)> For(string ytdlpPath, bool preferVp9 = false)
        =>
        [
            ("ytdl", "yes"),
            ("script-opts", "ytdl_hook-ytdl_path=" + ytdlpPath),
            ("ytdl-raw-options", preferVp9 ? $"no-playlist=,format-sort=\"{Vp9FirstSort}\"" : "no-playlist=")
        ];
}

/// <summary>
/// yt-dlp.exe beside the application executable, then each PATH directory.
/// The release zip places the pinned official yt-dlp.exe beside Ieseo.exe.
/// </summary>
public static class YtDlpLocator
{
    public const string ExecutableName = "yt-dlp.exe";

    public static string? Resolve(string? applicationDirectory, IEnumerable<string>? pathDirectories, Func<string, bool> exists)
    {
        if (!string.IsNullOrWhiteSpace(applicationDirectory))
        {
            var beside = Path.Combine(applicationDirectory, ExecutableName);
            if (exists(beside))
            {
                return beside;
            }
        }

        if (pathDirectories is null)
        {
            return null;
        }

        foreach (var directory in pathDirectories)
        {
            if (string.IsNullOrWhiteSpace(directory))
            {
                continue;
            }

            var candidate = Path.Combine(directory.Trim().Trim('"'), ExecutableName);
            if (exists(candidate))
            {
                return candidate;
            }
        }

        return null;
    }

    public static string? ResolveFromEnvironment()
    {
        var executable = Environment.ProcessPath;
        var directory = string.IsNullOrEmpty(executable)
            ? AppContext.BaseDirectory
            : Path.GetDirectoryName(executable);
        var path = Environment.GetEnvironmentVariable("PATH");
        var entries = string.IsNullOrEmpty(path) ? [] : path.Split(Path.PathSeparator);
        return Resolve(directory, entries, File.Exists);
    }
}
