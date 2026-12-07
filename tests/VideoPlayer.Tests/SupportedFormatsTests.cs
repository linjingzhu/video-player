using VideoPlayer.Core.Media;
using VideoPlayer.Core.Playback;

namespace VideoPlayer.Tests;

public class SupportedFormatsTests
{
    [Theory]
    [InlineData("h264", "H.264")]
    [InlineData("H.264 / AVC / MPEG-4 AVC / MPEG-4 part 10", "H.264")]
    [InlineData("h264 (H.264 / AVC / MPEG-4 AVC / MPEG-4 part 10)", "H.264")]
    [InlineData("H.265 / HEVC (High Efficiency Video Coding)", "HEVC")]
    [InlineData("Google VP9", "VP9")]
    [InlineData("Alliance for Open Media AV1", "AV1")]
    [InlineData("MPEG-4 part 2", "MPEG-4 ASP")]
    public void Mpvs_video_description_counts_as_a_supported_codec(string reported, string shown)
    {
        Assert.True(SupportedFormats.IsSupportedVideoCodec(reported));
        Assert.False(SupportedFormats.IsOutOfScopeCodec(reported));
        Assert.Equal(shown, SupportedFormats.DisplayCodecName(reported));
        Assert.Equal($"미지원 · {shown}", StatusText.Unsupported(reported));
    }

    [Theory]
    [InlineData("AAC (Advanced Audio Coding)", "AAC")]
    [InlineData("ATSC A/52A (AC-3)", "AC-3")]
    [InlineData("ATSC A/52B (AC-3, E-AC-3)", "E-AC-3")]
    [InlineData("MP3 (MPEG audio layer 3)", "MP3")]
    [InlineData("FLAC (Free Lossless Audio Codec)", "FLAC")]
    [InlineData("Opus (Opus Interactive Audio Codec)", "Opus")]
    [InlineData("PCM signed 16-bit little-endian", "PCM")]
    public void Mpvs_audio_description_counts_as_a_supported_codec(string reported, string shown)
    {
        Assert.True(SupportedFormats.IsSupportedAudioCodec(reported));
        Assert.Equal(shown, SupportedFormats.DisplayCodecName(reported));
    }

    [Fact]
    public void ProRes_stays_out_of_scope()
    {
        Assert.False(SupportedFormats.IsSupportedVideoCodec("prores"));
        Assert.True(SupportedFormats.IsOutOfScopeCodec("prores"));
    }
}
