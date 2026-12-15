using System.Globalization;
using System.Text;

namespace VideoPlayer.Core.Transcripts;

/// <summary>File name and body of the saved text, ported from yt2txt's output.py.</summary>
public static class TranscriptDocument
{
    public const string SourceManual = "출처: 수동 자막";
    public const string SourceAuto = "출처: 자동 자막";
    public const string SourceTranscript = "출처: 받아쓰기";

    private const int TitleLimit = 100;
    private const string Forbidden = "<>:\"/\\|?*";

    public static string SanitizeTitle(string? title, int limit = TitleLimit)
    {
        if (string.IsNullOrEmpty(title))
        {
            return "";
        }

        var kept = new StringBuilder();
        foreach (var character in title)
        {
            if (Forbidden.Contains(character) || character < 32 || character == 127)
            {
                continue;
            }

            kept.Append(character);
        }

        var cleaned = kept.ToString().Trim().TrimEnd(' ', '.');
        if (cleaned.Length > limit)
        {
            var cut = char.IsHighSurrogate(cleaned[limit - 1]) ? limit - 1 : limit;
            cleaned = cleaned[..cut].TrimEnd().TrimEnd('.');
        }

        return cleaned;
    }

    public static string BuildFileName(string videoId, string? title)
    {
        var safeId = SanitizeTitle(videoId, 80);
        if (safeId.Length == 0)
        {
            safeId = "video";
        }

        var safeTitle = SanitizeTitle(title);
        return safeTitle.Length > 0 ? $"{safeId}_{safeTitle}.txt" : $"{safeId}.txt";
    }

    public static string FormatTimestamp(double seconds)
    {
        if (double.IsNaN(seconds) || seconds < 0)
        {
            seconds = 0;
        }

        var total = (long)seconds;
        return string.Create(
            CultureInfo.InvariantCulture,
            $"[{total / 3600:00}:{total % 3600 / 60:00}:{total % 60:00}]");
    }

    public static string Render(string sourceLabel, IEnumerable<SubtitleLine> lines, bool timestamps)
    {
        var body = new List<string>();
        foreach (var line in lines)
        {
            foreach (var piece in line.Text.Split('\n'))
            {
                var text = piece.Trim();
                if (text.Length == 0)
                {
                    continue;
                }

                body.Add(timestamps ? $"{FormatTimestamp(line.Start)} {text}" : text);
            }
        }

        return body.Count > 0
            ? sourceLabel + "\n\n" + string.Join('\n', body) + "\n"
            : sourceLabel + "\n\n";
    }
}
