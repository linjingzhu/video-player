using System.Text;
using VideoPlayer.Core.Clip;
using VideoPlayer.Core.Library;
using VideoPlayer.Core.Playback;
using VideoPlayer.Core.Safety;
using VideoPlayer.Core.Series;
using VideoPlayer.Core.Subtitles;
using VideoPlayer.Core.Summary;
using VideoPlayer.Core.Transcripts;

namespace VideoPlayer.Tests;

/// <summary>Faults found by reading the whole app: ordinary files, folders and accidents that went wrong without a word.</summary>
public class EverydayFaultTests
{
    private const string Smi = "<SAMI><BODY><SYNC Start=1000><P>안녕하세요 &#39;친구&#39;<br>반갑습니다<SYNC Start=2000><P>&nbsp;</BODY></SAMI>";

    [Fact]
    public void Subtitles_in_korean_windows_encoding_and_utf16_are_readable()
    {
        var cp949 = CodePagesEncodingProvider.Instance.GetEncoding(949)!;
        foreach (var bytes in new[]
                 {
                     cp949.GetBytes(Smi),
                     Encoding.UTF8.GetBytes(Smi),
                     [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(Smi)],
                     [.. Encoding.Unicode.GetPreamble(), .. Encoding.Unicode.GetBytes(Smi)],
                     [.. Encoding.BigEndianUnicode.GetPreamble(), .. Encoding.BigEndianUnicode.GetBytes(Smi)]
                 })
        {
            using var workspace = new TempWorkspace();
            var cue = Assert.Single(SubtitleParser.ParseFile(workspace.File("a.smi", bytes)).Cues);
            Assert.Equal("안녕하세요 '친구' 반갑습니다", cue.Text);
        }
    }

    [Fact]
    public void One_damaged_letter_does_not_turn_a_utf8_subtitle_into_another_encoding()
    {
        var text = string.Concat(Enumerable.Repeat("가나다라마바사", 10));
        byte[] bytes = [.. Encoding.UTF8.GetBytes(text), 0xFF, .. Encoding.UTF8.GetBytes(text)];
        Assert.StartsWith(text, SubtitleParser.Decode(bytes), StringComparison.Ordinal);
    }

    [Fact]
    public void A_name_with_dots_in_it_still_finds_its_subtitle()
    {
        using var workspace = new TempWorkspace();
        var video = workspace.File("그래서...우리는.mkv", [1]);
        var subtitle = workspace.File("그래서...우리는.srt", [1]);
        var english = workspace.File("그래서...우리는.en.srt", [1]);
        Assert.Equal([subtitle, english], SubtitleLocator.FindAllTracks(video));
    }

    [Theory]
    [InlineData("""{"jumpSeconds":"15","volume":0.5}""")]
    [InlineData("""{"volume":"loud","jumpSeconds":null}""")]
    public void A_setting_of_the_wrong_kind_falls_back_instead_of_stopping_the_app(string json)
        => Assert.Equal(JumpInterval.DefaultSeconds, AppSettings.FromJson(json).JumpSeconds);

    [Fact]
    public void Lists_with_missing_fields_are_read_without_the_broken_rows()
    {
        Assert.Null(ResumeStore.FromJson("""{"entries":[],"continue":{"positionSeconds":3}}""").Continue);
        Assert.Empty(RecentStore.FromJson("""[{"size":3}, null]""").Items);
        Assert.Empty(RecentSeriesStore.FromJson("""[{"title":"x"}, null]""").Items);
        Assert.Equal("dQw4w9WgXcQ", Assert.Single(YouTubeListStore.FromJson("""{"items":[null,{"title":"x"},{"id":"dQw4w9WgXcQ","title":"y"}]}""").Items).Id);
    }

    [Fact]
    public void Saving_leaves_the_old_file_whole_when_the_new_one_cannot_be_written()
    {
        using var workspace = new TempWorkspace();
        Assert.True(SessionFiles.TryWrite(workspace.Data, "resume.json", "old"));
        Directory.CreateDirectory(Path.Combine(workspace.Data, "resume.json.tmp"));
        Assert.False(SessionFiles.TryWrite(workspace.Data, "resume.json", "new"));
        Assert.Equal("old", File.ReadAllText(Path.Combine(workspace.Data, "resume.json")));
        Directory.Delete(Path.Combine(workspace.Data, "resume.json.tmp"));
        Assert.True(SessionFiles.TryWrite(workspace.Data, "resume.json", "new"));
        Assert.Equal(["resume.json"], Directory.GetFileSystemEntries(workspace.Data).Select(Path.GetFileName));
    }

    [Fact]
    public void The_crash_log_starts_again_when_it_is_full()
    {
        using var workspace = new TempWorkspace();
        var log = Path.Combine(workspace.Data, CrashLog.FileName);
        File.WriteAllBytes(log, new byte[CrashLog.MaxBytes]);
        Assert.True(CrashLog.TryAppend(workspace.Data, "next"));
        Assert.Equal("next", File.ReadAllText(log));
        Assert.Equal(CrashLog.MaxBytes, new FileInfo(Path.Combine(workspace.Data, CrashLog.OldFileName)).Length);
    }

    [Fact]
    public void Episodes_follow_their_number_also_with_a_year_or_a_number_in_the_title()
    {
        string[] Order(params string[] names) => names.OrderBy(name => EpisodeParser.Parse(name)).ToArray();

        Assert.Equal(["응답하라 1988 1화.mp4", "응답하라 1988 2화.mp4", "응답하라 1988 10화.mp4"],
            Order("응답하라 1988 10화.mp4", "응답하라 1988 2화.mp4", "응답하라 1988 1화.mp4"));
        Assert.Equal(["Show 2 - 9.mkv", "Show 2 - 10.mkv"], Order("Show 2 - 10.mkv", "Show 2 - 9.mkv"));
        Assert.Equal(["강의 2.mp4", "강의 10.mp4"], Order("강의 10.mp4", "강의 2.mp4"));
        Assert.Equal(7, EpisodeParser.Parse("2024 Drama EP07 1080p.mkv").Episode);
        Assert.Equal(3, EpisodeParser.Parse("24시 E3.mkv").Episode);
        Assert.Equal(12, EpisodeParser.Parse("제12회 1080p.mkv").Episode);
        // Not an episode: a letter E at the end of a word, and "1080화질".
        Assert.Equal(5, EpisodeParser.Parse("5 Wall-E 1080p.mkv").Episode);
        Assert.Equal(4, EpisodeParser.Parse("4 1080화질.mkv").Episode);
    }

    [Fact]
    public void A_folder_with_an_opening_does_not_hide_the_episodes_beside_it()
    {
        using var workspace = new TempWorkspace();
        workspace.File("1화.mkv", [1]);
        workspace.File("2화.mkv", [1]);
        Directory.CreateDirectory(Path.Combine(workspace.Root, "OP"));
        workspace.File(Path.Combine("OP", "opening.mkv"), [1]);

        var show = SeriesScanner.Scan(workspace.Root);

        Assert.Equal(["1화.mkv", "2화.mkv", "opening.mkv"], show.Seasons.SelectMany(season => season.Episodes).Select(episode => episode.FileName));
    }

    [Fact]
    public void The_place_is_saved_while_the_video_plays_on()
    {
        using var workspace = new TempWorkspace();
        var engine = new FakeMediaEngine();
        var session = new PlaybackSession(engine, workspace.Data);
        var video = workspace.File("a.mkv", [1]);
        Assert.True(session.Open(video).Success);
        engine.Duration = 3600;
        engine.Seek(100);
        var start = DateTimeOffset.UtcNow;
        double Saved() => new PlaybackSession(new FakeMediaEngine(), workspace.Data).Resume.PositionOrZero(video, 1);

        session.Tick(start);
        Assert.Equal(0, Saved());
        engine.Seek(115);
        session.Tick(start + PlaybackSession.PlayingCheckpointEvery);
        Assert.Equal(115, Saved());
        engine.Seek(118);
        session.Tick(start + PlaybackSession.PlayingCheckpointEvery + TimeSpan.FromSeconds(3));
        Assert.Equal(115, Saved());
    }

    [Fact]
    public void Of_several_videos_the_first_episode_plays()
    {
        using var workspace = new TempWorkspace();
        var files = new[] { "S01E10.mkv", "S01E02.mkv", "S01E01.mkv" }.Select(name => workspace.File(name, [1])).ToArray();
        var session = new PlaybackSession(new FakeMediaEngine(), workspace.Data);
        Assert.True(Assert.Single(session.Drop(files)).Success);
        Assert.Equal(files[2], session.Current?.Path);
        Assert.True(session.Shell.Transport.HasNext);
    }

    [Fact]
    public void A_folder_that_is_gone_says_so_and_leaves_the_recent_list()
    {
        using var workspace = new TempWorkspace();
        var folder = Path.Combine(workspace.Root, "작품");
        Directory.CreateDirectory(folder);
        workspace.File(Path.Combine("작품", "1화.mkv"), [1]);
        var session = new PlaybackSession(new FakeMediaEngine(), workspace.Data);
        Assert.True(session.TryOpenSeriesFolder(folder));
        Directory.Delete(folder, true);

        Assert.False(session.TryOpenSeriesFolder(folder));
        Assert.Equal("폴더를 찾을 수 없습니다.", session.Shell.Status.Text);
        Assert.Empty(session.RecentSeries.Items);
        Assert.False(session.TryOpenSeriesFolder(@"\\nas\video"));
        Assert.Contains("네트워크", session.Shell.Status.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void A_window_left_on_a_screen_that_is_gone_opens_on_the_one_that_is_there()
    {
        var desktop = new WindowBounds(0, 0, 1920, 1080);
        var away = new WindowBounds(2500, 100, 1280, 800);
        Assert.Equal(new WindowBounds(320, 140, 1280, 800), away.KeepOn(desktop));
        Assert.Equal(away, away.KeepOn(new WindowBounds(0, 0, 3840, 1080)));
        var left = new WindowBounds(-1500, 100, 1280, 800);
        Assert.Equal(left, left.KeepOn(new WindowBounds(-1920, 0, 3840, 1080)));
        Assert.Equal(80, WindowBounds.Default.KeepOn(desktop).X);
    }

    [Fact]
    public void A_bot_check_and_a_removed_video_are_named_for_what_they_are()
    {
        const string bot = "ERROR: [youtube] abc: Sign in to confirm you’re not a bot. Use --cookies-from-browser";
        Assert.Equal(YtDlpErrors.BotCheck, YtDlpErrors.Describe(bot));
        Assert.Equal(YtDlpErrors.BotCheck, YouTubeDownload.Describe(new ToolResult(1, "", bot)));
        Assert.Equal(YtDlpErrors.AgeRestricted, YtDlpErrors.Describe("Sign in to confirm your age"));
        Assert.Equal(YtDlpErrors.Removed, YtDlpErrors.Describe("Video unavailable. This video has been removed by the uploader"));
    }

    [Fact]
    public void A_copied_clip_leaves_out_the_data_tracks_of_phones_and_cameras()
    {
        var arguments = ClipSave.BuildArguments(new ClipJob("a.mov", "a", "/tmp", 1, 5, ClipFormat.StreamCopy, null, false), "/tmp/out.mov");
        Assert.Contains("-dn", arguments);
        Assert.Contains("-ignore_unknown", arguments);
        Assert.Equal("/tmp/out.mov", arguments[^1]);
    }
}
