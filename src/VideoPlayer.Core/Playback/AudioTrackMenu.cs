namespace VideoPlayer.Core.Playback;

/// <summary>The rows of 보기 > 음성: one for each sound track in the video, named by language, title and format.</summary>
public static class AudioTrackMenu
{
    public const string MenuHeader = "음성";
    public const string NoTrack = "소리 없는 영상";
    public const string OneTrack = "음성이 하나뿐";

    // Files name a language with two or three letters, and with either of two three-letter codes for some.
    private static readonly Dictionary<string, string> Languages = new(StringComparer.OrdinalIgnoreCase)
    {
        ["ko"] = "한국어", ["kor"] = "한국어",
        ["en"] = "영어", ["eng"] = "영어",
        ["ja"] = "일본어", ["jpn"] = "일본어",
        ["zh"] = "중국어", ["zho"] = "중국어", ["chi"] = "중국어",
        ["fr"] = "프랑스어", ["fra"] = "프랑스어", ["fre"] = "프랑스어",
        ["de"] = "독일어", ["deu"] = "독일어", ["ger"] = "독일어",
        ["es"] = "스페인어", ["spa"] = "스페인어",
        ["it"] = "이탈리아어", ["ita"] = "이탈리아어",
        ["ru"] = "러시아어", ["rus"] = "러시아어",
        ["th"] = "태국어", ["tha"] = "태국어",
        ["vi"] = "베트남어", ["vie"] = "베트남어"
    };

    public static string? LanguageName(string? code)
    {
        if (string.IsNullOrWhiteSpace(code) || code.Trim().ToLowerInvariant() is "und" or "mis" or "zxx")
        {
            return null;
        }

        var value = code.Trim();
        return Languages.TryGetValue(value.Split('-', '_')[0], out var name) ? name : value;
    }

    public static string Label(MediaAudioTrack track, int index)
    {
        var parts = new[]
        {
            LanguageName(track.Language),
            string.IsNullOrWhiteSpace(track.Title) ? null : track.Title.Trim(),
            string.IsNullOrWhiteSpace(track.Codec) ? null : Media.SupportedFormats.DisplayCodecName(track.Codec),
            ChannelName(track.Channels)
        };
        return $"{index + 1}. {string.Join(" · ", parts.OfType<string>().DefaultIfEmpty(MenuHeader))}";
    }

    /// <summary>Why the row is grey, or null when there is something to choose.</summary>
    public static string? DisabledReason(int tracks) => tracks switch
    {
        0 => NoTrack,
        1 => OneTrack,
        _ => null
    };

    private static string? ChannelName(int channels) => channels switch
    {
        <= 0 => null,
        1 => "모노",
        2 => "스테레오",
        6 => "5.1채널",
        8 => "7.1채널",
        _ => $"{channels}채널"
    };
}
