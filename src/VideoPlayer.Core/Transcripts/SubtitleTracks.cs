using System.Text.Json;

namespace VideoPlayer.Core.Transcripts;

/// <summary>Kind is "manual" or "auto"; Lang is the key in the video's subtitle table.</summary>
public sealed record SubtitleChoice(string Kind, string Lang)
{
    public bool IsAuto => Kind == "auto";
}

/// <summary>
/// Picks the subtitle track to use from a yt-dlp info JSON. Ported from yt2txt's subtitles.py:
/// the video's original language only, manual captions before automatic ones. A video whose original
/// language is unknown gives one manual track instead: English, else the first one.
/// </summary>
public static class SubtitleTracks
{
    private const string OrigSuffix = "-orig";

    // yt-dlp lists the chat replay among the subtitles.
    private const string LiveChat = "live-chat";

    private static string Norm(string code) => code.Trim().ToLowerInvariant().Replace('_', '-');

    private static string ForCompare(string code)
    {
        var norm = Norm(code);
        return norm.EndsWith(OrigSuffix, StringComparison.Ordinal) ? norm[..^OrigSuffix.Length] : norm;
    }

    private static bool HasFormats(JsonElement tracks)
        => tracks.ValueKind switch
        {
            JsonValueKind.Object => true,
            JsonValueKind.Array => tracks.EnumerateArray().Any(item => item.ValueKind == JsonValueKind.Object),
            _ => false
        };

    private static Dictionary<string, JsonElement> Group(JsonElement info, string name)
    {
        var result = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        if (info.ValueKind == JsonValueKind.Object
            && info.TryGetProperty(name, out var group)
            && group.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in group.EnumerateObject())
            {
                result[property.Name] = property.Value;
            }
        }

        return result;
    }

    public static string? OriginalLanguage(JsonElement info)
    {
        var marked = new List<string>();
        foreach (var name in new[] { "automatic_captions", "subtitles" })
        {
            foreach (var (key, tracks) in Group(info, name))
            {
                var norm = Norm(key);
                if (!HasFormats(tracks) || !norm.EndsWith(OrigSuffix, StringComparison.Ordinal))
                {
                    continue;
                }

                var baseCode = norm[..^OrigSuffix.Length].Trim('-');
                if (baseCode.Length > 0)
                {
                    marked.Add(baseCode);
                }
            }
        }

        if (marked.Count > 0)
        {
            return marked.Distinct().OrderBy(item => item.Length).ThenBy(item => item, StringComparer.Ordinal).First();
        }

        foreach (var name in new[] { "original_language", "language" })
        {
            if (info.ValueKind == JsonValueKind.Object
                && info.TryGetProperty(name, out var value)
                && value.ValueKind == JsonValueKind.String
                && value.GetString() is { } text
                && text.Trim().Split('+', 2)[0].Trim() is { Length: > 0 } token)
            {
                return token;
            }
        }

        return null;
    }

    public static string? MatchLanguageKey(IEnumerable<string> keys, string code)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            return null;
        }

        var wanted = ForCompare(code);
        var baseCode = wanted.Split('-')[0];
        var exact = new List<string>();
        var sameBase = new List<string>();
        foreach (var key in keys)
        {
            var compared = ForCompare(key);
            if (compared == wanted || Norm(key) == wanted)
            {
                exact.Add(key);
            }
            else if (compared.Split('-')[0] == baseCode)
            {
                sameBase.Add(key);
            }
        }

        if (exact.Count > 0)
        {
            return exact
                .OrderBy(key => Norm(key).EndsWith(OrigSuffix, StringComparison.Ordinal) ? 1 : 0)
                .ThenBy(key => Norm(key).Length)
                .ThenBy(key => key, StringComparer.Ordinal)
                .First();
        }

        return sameBase
            .OrderBy(key => ForCompare(key) == baseCode ? 0 : 1)
            .ThenBy(key => Norm(key).EndsWith(OrigSuffix, StringComparison.Ordinal) ? 0 : 1)
            .ThenBy(key => ForCompare(key).Length)
            .ThenBy(key => key, StringComparer.Ordinal)
            .FirstOrDefault();
    }

    private static SubtitleChoice? ManualWithoutLanguage(JsonElement info)
    {
        // Read from the JSON itself: "first" means the order of the video's table.
        if (info.ValueKind != JsonValueKind.Object
            || !info.TryGetProperty("subtitles", out var group)
            || group.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var keys = group.EnumerateObject()
            .Where(track => Norm(track.Name) != LiveChat && HasFormats(track.Value))
            .Select(track => track.Name)
            .ToList();
        var key = MatchLanguageKey(keys, "en") ?? keys.FirstOrDefault();
        return key is null ? null : new SubtitleChoice("manual", key);
    }

    /// <summary>
    /// Manual track first, then automatic. With no <paramref name="lang"/> the original language is used; when that
    /// is unknown too, only a manual track is offered (see <see cref="ManualWithoutLanguage"/>).
    /// </summary>
    public static IReadOnlyList<SubtitleChoice> Choices(JsonElement info, string? lang)
    {
        var target = string.IsNullOrWhiteSpace(lang) ? OriginalLanguage(info) : lang.Trim();
        if (string.IsNullOrEmpty(target))
        {
            return ManualWithoutLanguage(info) is { } manual ? [manual] : [];
        }

        var choices = new List<SubtitleChoice>();
        foreach (var (name, kind) in new[] { ("subtitles", "manual"), ("automatic_captions", "auto") })
        {
            var group = Group(info, name);
            var key = MatchLanguageKey(group.Keys, target);
            if (key is not null && HasFormats(group[key]))
            {
                choices.Add(new SubtitleChoice(kind, key));
            }
        }

        return choices;
    }
}
