namespace VideoPlayer.Core.Media;

public static class SupportedFormats
{
    /// <summary>For saving under another name. The open dialogs have their own, because a subtitle can be opened as well.</summary>
    public const string VideoFileFilter = "영상 파일|" + VideoPattern + "|모든 파일|*.*";
    public const string OpenFileFilter = "영상과 자막|" + VideoPattern + ";" + SubtitlePattern + "|모든 파일|*.*";
    public const string SubtitleFileFilter = "자막 파일|" + SubtitlePattern;
    private const string VideoPattern = "*.mp4;*.mkv;*.avi;*.wmv;*.mov;*.webm";
    private const string SubtitlePattern = "*.srt;*.smi;*.sami";

    public static readonly IReadOnlySet<string> Containers = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        ".mp4", ".mkv", ".avi", ".wmv", ".mov", ".webm"
    };

    /// <summary>Pictures the player shows as a viewer. They are kept apart from <see cref="Containers"/>: a folder of episodes must not list its posters.</summary>
    public static readonly IReadOnlySet<string> ImageExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        ".png", ".jpg", ".jpeg", ".webp", ".gif"
    };

    public static readonly IReadOnlySet<string> VideoCodecs = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "h264", "avc", "avc1", "hevc", "h265", "hev1", "hvc1",
        "vp8", "vp08", "vp9", "vp09", "av1", "av01", "mpeg4", "mpeg-4", "xvid", "divx",
        // What a WMV file holds, and the older DivX 3 found in AVI files.
        "wmv1", "wmv2", "wmv3", "vc1", "msmpeg4v1", "msmpeg4v2", "msmpeg4v3",
        // Old recordings, digital cameras and early phones.
        "mpeg2video", "mjpeg", "h263",
        // What the pictures hold; a jpg is "mjpeg" above.
        "png", "webp", "gif"
    };

    public static readonly IReadOnlySet<string> AudioCodecs = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "aac", "mp4a", "ac3", "ac-3", "eac3", "eac-3", "ec-3",
        "mp3", "mpga", "flac", "opus", "vorbis", "libvorbis",
        "pcm", "pcm_s16le", "pcm_s24le", "pcm_s32le", "pcm_bluray",
        "wmav1", "wmav2", "wmapro"
    };

    public static readonly IReadOnlySet<string> SubtitleExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        ".srt", ".smi", ".sami"
    };

    public static readonly IReadOnlySet<string> OutOfScopeCodecs = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "prores", "apcn", "apch", "apco", "ap4h",
        "dnxhd", "dnxhr",
        "braw", "r3d", "ari", "cinema dng", "raw",
        "wmv-drm", "wmv_drm", "mss2"
    };

    public static readonly IReadOnlySet<string> OutOfScopeContainers = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        ".iso", ".ifo", ".vob", ".braw", ".r3d", ".dng"
    };

    public static bool IsSupportedContainer(string? pathOrExtension)
    {
        var ext = NormalizeExtension(pathOrExtension);
        return ext is not null && Containers.Contains(ext);
    }

    public static bool IsImage(string? pathOrExtension)
    {
        var ext = NormalizeExtension(pathOrExtension);
        return ext is not null && ImageExtensions.Contains(ext);
    }

    /// <summary>A GIF moves: it can be paused and has a place in time. The other pictures stand still.</summary>
    public static bool IsStillImage(string? pathOrExtension)
        => IsImage(pathOrExtension) && NormalizeExtension(pathOrExtension) != ".gif";

    public static bool IsSubtitleFile(string? pathOrExtension)
    {
        var ext = NormalizeExtension(pathOrExtension);
        return ext is not null && SubtitleExtensions.Contains(ext);
    }

    public static bool IsOutOfScopeContainer(string? pathOrExtension)
    {
        var ext = NormalizeExtension(pathOrExtension);
        return ext is not null && OutOfScopeContainers.Contains(ext);
    }

    public static bool IsSupportedVideoCodec(string? codec)
        => codec is not null && VideoCodecs.Contains(NormalizeCodec(codec));

    public static bool IsSupportedAudioCodec(string? codec)
        => codec is not null && AudioCodecs.Contains(NormalizeCodec(codec));

    public static bool IsOutOfScopeCodec(string? codec)
        => codec is not null && OutOfScopeCodecs.Contains(NormalizeCodec(codec));

    public static string NormalizeCodec(string codec)
    {
        var value = codec.Trim().ToLowerInvariant();
        value = value.Replace("video/", "", StringComparison.Ordinal)
            .Replace("audio/", "", StringComparison.Ordinal);
        if (value.StartsWith("v_", StringComparison.Ordinal))
        {
            value = value[2..];
        }

        if (value.StartsWith("a_", StringComparison.Ordinal))
        {
            value = value[2..];
        }

        var described = value.IndexOf(" (", StringComparison.Ordinal);
        if (described > 0 && !value[..described].Contains(' '))
        {
            value = value[..described];
        }

        return value switch
        {
            "avc1" or "avc" or "x264" or "h.264" or "h.264 / avc / mpeg-4 avc / mpeg-4 part 10" => "h264",
            "hev1" or "hvc1" or "h265" or "h.265" or "h.265 / hevc (high efficiency video coding)" => "hevc",
            "vp08" or "vp8" or "on2 vp8" => "vp8",
            "vp09" or "google vp9" => "vp9",
            "av01" or "alliance for open media av1" => "av1",
            "xvid" or "divx" or "mp4v" or "mpeg-4 visual" or "mpeg-4 asp" or "mpeg-4 part 2" => "mpeg4",
            "ac-3" or "atsc a/52a (ac-3)" => "ac3",
            "eac-3" or "ec-3" or "e-ac-3" or "atsc a/52b (ac-3, e-ac-3)" => "eac3",
            "mp4a" => "aac",
            "libvorbis" => "vorbis",
            "pcm signed 16-bit little-endian" => "pcm_s16le",
            "pcm signed 24-bit little-endian" => "pcm_s24le",
            "pcm signed 32-bit little-endian" => "pcm_s32le",
            "pcm signed 16|20|24-bit big-endian for blu-ray media" => "pcm_bluray",
            _ => value
        };
    }

    public static string DisplayCodecName(string? codec)
    {
        if (string.IsNullOrWhiteSpace(codec))
        {
            return "알 수 없음";
        }

        return NormalizeCodec(codec) switch
        {
            "h264" => "H.264",
            "hevc" => "HEVC",
            "vp8" => "VP8",
            "vp9" => "VP9",
            "av1" => "AV1",
            "mpeg4" => "MPEG-4 ASP",
            "wmv1" => "WMV 7",
            "wmv2" => "WMV 8",
            "wmv3" => "WMV 9",
            "vc1" => "VC-1",
            "msmpeg4v1" or "msmpeg4v2" or "msmpeg4v3" => "DivX 3",
            "mpeg2video" => "MPEG-2",
            "mjpeg" => "Motion JPEG",
            "h263" => "H.263",
            "wmav1" or "wmav2" => "WMA",
            "wmapro" => "WMA Pro",
            "aac" => "AAC",
            "ac3" => "AC-3",
            "eac3" => "E-AC-3",
            "mp3" => "MP3",
            "flac" => "FLAC",
            "opus" => "Opus",
            "vorbis" => "Vorbis",
            "pcm" or "pcm_s16le" or "pcm_s24le" or "pcm_s32le" => "PCM",
            var other => other.ToUpperInvariant()
        };
    }

    public static string? NormalizeExtension(string? pathOrExtension)
    {
        if (string.IsNullOrWhiteSpace(pathOrExtension))
        {
            return null;
        }

        var value = pathOrExtension.Trim();
        if (value.Contains('.', StringComparison.Ordinal) && !value.StartsWith('.'))
        {
            value = Path.GetExtension(value);
        }

        if (string.IsNullOrEmpty(value))
        {
            return null;
        }

        return value.StartsWith('.') ? value.ToLowerInvariant() : "." + value.ToLowerInvariant();
    }
}
