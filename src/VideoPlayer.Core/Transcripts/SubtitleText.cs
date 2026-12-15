using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace VideoPlayer.Core.Transcripts;

public sealed record SubtitleCue(double Start, IReadOnlyList<string> Lines);

public readonly record struct SubtitleLine(double Start, string Text);

/// <summary>
/// Turns VTT, SRT and YouTube json3 subtitle text into timed lines. Ported from yt2txt's
/// subtitles.py. Automatic captions repeat the previous phrase while they roll, so those are
/// de-duplicated by word overlap; manual captions keep every line.
/// </summary>
public static class SubtitleText
{
    private const string Punctuation = ".,!?？！。、\"'“”‘’…~:;()[]{}<>";
    private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(2);

    private static readonly Regex Tag = new("<[^>]*>", RegexOptions.None, RegexTimeout);
    private static readonly Regex Ass = new("\\{[^}]*\\}", RegexOptions.None, RegexTimeout);
    private static readonly Regex Spaces = new("\\s+", RegexOptions.None, RegexTimeout);
    private static readonly Regex BlockBreak = new("\\n\\s*\\n", RegexOptions.None, RegexTimeout);
    private static readonly Regex LongTime = new("([0-9]+):([0-9]{2}):([0-9]{2})[.,]([0-9]{1,3})", RegexOptions.None, RegexTimeout);
    private static readonly Regex ShortTime = new("([0-9]+):([0-9]{2})[.,]([0-9]{1,3})", RegexOptions.None, RegexTimeout);

    public static double? ParseTimestamp(string token)
    {
        var longMatch = LongTime.Match(token);
        if (longMatch.Success)
        {
            return Num(longMatch.Groups[1].Value) * 3600
                + Num(longMatch.Groups[2].Value) * 60
                + Num(longMatch.Groups[3].Value)
                + Millis(longMatch.Groups[4].Value) / 1000.0;
        }

        var shortMatch = ShortTime.Match(token);
        if (shortMatch.Success)
        {
            return Num(shortMatch.Groups[1].Value) * 60
                + Num(shortMatch.Groups[2].Value)
                + Millis(shortMatch.Groups[3].Value) / 1000.0;
        }

        return null;
    }

    private static double Num(string digits) => double.Parse(digits, System.Globalization.CultureInfo.InvariantCulture);

    private static double Millis(string digits) => Num(digits.PadRight(3, '0'));

    public static string CleanLine(string line)
    {
        var text = WebUtility.HtmlDecode(line.Replace("\u00a0", " ").Replace("\ufeff", ""));
        text = Tag.Replace(text, "");
        text = Ass.Replace(text, "");
        text = WebUtility.HtmlDecode(text).Replace("\u00a0", " ").Replace("\ufeff", "");
        text = Spaces.Replace(text, " ").Trim();
        if (text.StartsWith(">>", StringComparison.Ordinal))
        {
            text = text[2..].Trim();
        }

        return text;
    }

    public static IReadOnlyList<SubtitleCue> ParseVttOrSrt(string raw)
    {
        var text = raw.Replace("\r\n", "\n").Replace('\r', '\n').TrimStart('\ufeff');
        var cues = new List<SubtitleCue>();
        foreach (var block in BlockBreak.Split(text))
        {
            var rows = block.Split('\n')
                .Select(row => row.Trim())
                .Where(row => row.Length > 0)
                .ToList();
            var timingAt = rows.FindIndex(row => row.Contains("-->", StringComparison.Ordinal));
            if (timingAt < 0)
            {
                continue;
            }

            var start = ParseTimestamp(rows[timingAt].Split("-->", 2)[0]);
            if (start is null)
            {
                continue;
            }

            var lines = rows.Skip(timingAt + 1).Select(CleanLine).Where(line => line.Length > 0).ToList();
            if (lines.Count > 0)
            {
                cues.Add(new SubtitleCue(start.Value, lines));
            }
        }

        return cues;
    }

    public static IReadOnlyList<SubtitleCue> ParseJson3(string raw)
    {
        var cues = new List<SubtitleCue>();
        try
        {
            using var document = JsonDocument.Parse(raw);
            if (document.RootElement.ValueKind != JsonValueKind.Object
                || !document.RootElement.TryGetProperty("events", out var events)
                || events.ValueKind != JsonValueKind.Array)
            {
                return cues;
            }

            foreach (var item in events.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object)
                {
                    continue;
                }

                var parts = new List<string>();
                if (item.TryGetProperty("segs", out var segs) && segs.ValueKind == JsonValueKind.Array)
                {
                    foreach (var seg in segs.EnumerateArray())
                    {
                        if (seg.ValueKind == JsonValueKind.Object
                            && seg.TryGetProperty("utf8", out var utf8)
                            && utf8.ValueKind == JsonValueKind.String)
                        {
                            parts.Add(utf8.GetString() ?? "");
                        }
                    }
                }

                var line = CleanLine(string.Concat(parts).Replace('\n', ' '));
                if (line.Length == 0)
                {
                    continue;
                }

                var start = 0.0;
                if (item.TryGetProperty("tStartMs", out var startMs) && startMs.ValueKind == JsonValueKind.Number)
                {
                    start = startMs.GetDouble() / 1000.0;
                }

                cues.Add(new SubtitleCue(start, [line]));
            }
        }
        catch (JsonException)
        {
            return [];
        }

        return cues;
    }

    private static string Compare(string word) => word.Trim(Punctuation.ToCharArray()).ToLowerInvariant();

    private static int WordOverlap(List<string> previous, List<string> current)
    {
        if (previous.Count == 0 || current.Count == 0)
        {
            return 0;
        }

        var previousNorm = previous.Select(Compare).ToList();
        var currentNorm = current.Select(Compare).ToList();
        var most = Math.Min(previous.Count, current.Count);
        for (var size = most; size > 0; size--)
        {
            var window = currentNorm.Take(size).ToList();
            if (window.SequenceEqual(previousNorm.Skip(previousNorm.Count - size)) && window.Any(word => word.Length > 0))
            {
                return size;
            }
        }

        return 0;
    }

    public static IReadOnlyList<SubtitleLine> CuesToLines(IReadOnlyList<SubtitleCue> cues, bool dedupe)
    {
        if (!dedupe)
        {
            return cues
                .SelectMany(cue => cue.Lines.Where(line => line.Trim().Length > 0).Select(line => new SubtitleLine(cue.Start, line)))
                .ToList();
        }

        var result = new List<SubtitleLine>();
        var previous = new List<string>();
        foreach (var cue in cues)
        {
            var words = string.Join(' ', cue.Lines).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).ToList();
            if (words.Count == 0)
            {
                continue;
            }

            var overlap = WordOverlap(previous, words);
            if (overlap >= words.Count)
            {
                previous = words;
                continue;
            }

            var fresh = words.Skip(overlap).ToList();
            if (fresh.Count > 0)
            {
                result.Add(new SubtitleLine(cue.Start, string.Join(' ', fresh)));
            }

            previous = words;
        }

        return result;
    }

    public static IReadOnlyList<SubtitleLine> ToLines(string raw, string? ext, bool dedupe)
    {
        var kind = (ext ?? "").ToLowerInvariant();
        var stripped = raw.TrimStart('\ufeff', ' ', '\t', '\r', '\n');
        var head = stripped.Length > 800 ? stripped[..800] : stripped;
        var cues = kind == "json3" || (stripped.StartsWith('{') && head.Contains("\"events\"", StringComparison.Ordinal))
            ? ParseJson3(raw)
            : ParseVttOrSrt(raw);
        return CuesToLines(cues, dedupe);
    }

    /// <summary>False for an HTML error page saved in place of a subtitle file.</summary>
    public static bool LooksLikeSubtitle(string raw)
    {
        var head = raw.TrimStart('\ufeff', ' ', '\t', '\r', '\n');
        head = (head.Length > 200 ? head[..200] : head).ToLowerInvariant();
        return !(head.StartsWith("<!doctype html", StringComparison.Ordinal) || head.StartsWith("<html", StringComparison.Ordinal));
    }
}
