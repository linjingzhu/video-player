using VideoPlayer.Core.Clip;
using VideoPlayer.Core.Playback;

namespace VideoPlayer.Tests;

/// <summary>The rows of 보기 > 음성 and what a choice changes. Switching the sound itself is checked with real libmpv in VideoPlayer.Smoke.</summary>
public class AudioTrackTests
{
    private static readonly MediaAudioTrack English = new(1, "eng", null, "aac", 2);
    private static readonly MediaAudioTrack Korean = new(2, "kor", "더빙", "ac3", 6);

    [Fact]
    public void A_row_names_language_title_format_and_channels()
    {
        Assert.Equal("1. 영어 · AAC · 스테레오", AudioTrackMenu.Label(English, 0));
        Assert.Equal("2. 한국어 · 더빙 · AC-3 · 5.1채널", AudioTrackMenu.Label(Korean, 1));
        Assert.Equal("1. 음성", AudioTrackMenu.Label(new MediaAudioTrack(1, "und", " ", null, 0), 0));
        Assert.Equal("영어", AudioTrackMenu.LanguageName("en-US"));
        Assert.Equal("tlh", AudioTrackMenu.LanguageName("tlh"));
    }

    [Fact]
    public void There_is_a_choice_only_with_two_tracks_and_the_exact_clip_keeps_it()
    {
        using var workspace = new TempWorkspace();
        var engine = new FakeMediaEngine { AudioTracks = [English] };
        var session = new PlaybackSession(engine, workspace.Data);
        Assert.False(session.CanChooseAudioTrack);
        Assert.False(session.SelectAudioTrack(1));

        session.Open(workspace.File("one.mkv", [1]));
        Assert.False(session.CanChooseAudioTrack);
        Assert.Equal(AudioTrackMenu.OneTrack, AudioTrackMenu.DisabledReason(session.AudioTracks.Count));

        engine.AudioTracks = [English, Korean];
        session.Open(workspace.File("two.mkv", [1, 2]));
        Assert.True(session.CanChooseAudioTrack);
        Assert.False(session.SelectAudioTrack(3));
        Assert.True(session.SelectAudioTrack(2));
        Assert.Equal(2, session.SelectedAudioTrack);
        Assert.Equal(1, session.PrepareClipSave(out _)?.AudioIndex);

        var exact = new ClipJob("two.mkv", "two", "/tmp/out", 1, 2, ClipFormat.Exact, null, false, 1);
        Assert.Contains("0:a:1?", ClipSave.BuildArguments(exact, "/tmp/out/two.mp4"));

        session.Clear();
        Assert.Empty(session.AudioTracks);
    }
}
