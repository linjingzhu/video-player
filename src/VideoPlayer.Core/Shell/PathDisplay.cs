namespace VideoPlayer.Core.Shell;

/// <summary>Shows a folder path in a banner: the whole path when it fits, otherwise the middle is replaced by an ellipsis.</summary>
public static class PathDisplay
{
    public const int BannerMaxChars = 52;
    private const string Ellipsis = "…";

    public static string Shorten(string? path, int maxChars = BannerMaxChars)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return "";
        }

        var text = path.Trim();
        if (maxChars < 8 || text.Length <= maxChars)
        {
            return text;
        }

        // Keep the drive or first folder and the last two folders, which are what a person recognises.
        var parts = text.Split(['\\', '/'], StringSplitOptions.RemoveEmptyEntries);
        var separator = text.Contains('\\') ? '\\' : '/';
        if (parts.Length >= 4)
        {
            var head = parts[0] + separator;
            var tail = string.Join(separator, parts[^2..]);
            var joined = head + Ellipsis + separator + tail;
            if (joined.Length <= maxChars)
            {
                return joined;
            }

            tail = parts[^1];
            joined = head + Ellipsis + separator + tail;
            if (joined.Length <= maxChars)
            {
                return joined;
            }
        }

        var keepEnd = (maxChars - 1) / 2;
        var keepStart = maxChars - 1 - keepEnd;
        return text[..keepStart] + Ellipsis + text[^keepEnd..];
    }
}
