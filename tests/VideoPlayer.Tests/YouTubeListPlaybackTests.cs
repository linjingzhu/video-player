using VideoPlayer.Core.Playback;

namespace VideoPlayer.Tests;

public class YouTubeListPlaybackTests
{
    private const string A = "AAAAAAAAAAA";
    private const string B = "BBBBBBBBBBB";
    private const string C = "CCCCCCCCCCC";
    private const string D = "DDDDDDDDDDD";
    private const string Unlisted = "XXXXXXXXXXX";
    private const string Playlist = "PLabcdefghijkl";

    [Fact]
    public void Scan_keeps_youtube_links_in_order_without_duplicates()
    {
        var text = $"""
            첫째 https://www.youtube.com/watch?v={A}&list={Playlist}
            https://youtu.be/{B}?t=3, www.youtube.com/shorts/{C}.
            https://m.youtube.com/watch?v={A}
            https://example.com/watch?v={D}
            https://www.youtube.com/playlist?list={Playlist}
            """;

        var scan = YouTubeLinks.Scan(text);

        Assert.Equal([A, B, C], scan.VideoIds);
        Assert.Equal(["https://www.youtube.com/playlist?list=" + Playlist], scan.PlaylistUrls);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("그냥 글자 https://example.com/a.mp4")]
    public void Scan_of_text_without_youtube_links_is_empty(string? text)
        => Assert.True(YouTubeLinks.Scan(text).IsEmpty);

    [Fact]
    public void Scan_keeps_text_order_and_ignores_prefixed_hosts_and_trailing_marks()
    {
        var scan = YouTubeLinks.Scan(
            $"https://www.youtube.com/playlist?list={Playlist} https://youtu.be/{A}! see notyoutube.com/watch?v={B} https://youtu.be/{C}?");

        Assert.Equal<string?>([null, A, C], scan.Entries.Select(entry => entry.VideoId));
        Assert.Equal(["https://www.youtube.com/playlist?list=" + Playlist], scan.PlaylistUrls);
    }

    [Fact]
    public void A_playlist_pasted_before_a_video_stays_before_it_in_the_list()
    {
        using var workspace = new TempWorkspace();
        var session = new PlaybackSession(new FakeMediaEngine(), workspace.Data, ytdlpResolver: () => "yt-dlp.exe");

        session.AddYouTubeLinks(
            $"https://www.youtube.com/playlist?list={Playlist}\nhttps://youtu.be/{A}",
            "yt-dlp.exe",
            new ListProcess($"목록\t{C}\t셋째\n목록\t{D}\t넷째\n"));

        Assert.Equal([C, D, A], session.YouTubeList.Items.Select(item => item.Id));
    }

    [Fact]
    public void A_full_list_says_so_instead_of_dropping_links_silently()
    {
        using var workspace = new TempWorkspace();
        var session = new PlaybackSession(new FakeMediaEngine(), workspace.Data, ytdlpResolver: () => "yt-dlp.exe");
        session.YouTubeList.Replace(
            null,
            Enumerable.Range(0, YouTubeListStore.MaxItems).Select(index => new YouTubeListItem(index.ToString("D11"), "t")).ToList());

        var result = session.AddYouTubeLinks($"https://youtu.be/{A}", "yt-dlp.exe", new ListProcess(""));

        Assert.False(result.Success);
        Assert.Equal(YouTubeListSave.ListFull, result.Status);
        Assert.Equal(0, result.Added);
        Assert.Equal(YouTubeListStore.MaxItems, session.YouTubeList.Items.Count);
        Assert.DoesNotContain(session.YouTubeList.Items, item => item.Id == A);
    }

    [Fact]
    public void Adding_links_appends_without_duplicates_and_keeps_saved_items()
    {
        using var workspace = new TempWorkspace();
        var session = new PlaybackSession(new FakeMediaEngine(), workspace.Data, ytdlpResolver: () => "yt-dlp.exe");
        session.YouTubeList.Add(A, "첫 영상");
        var process = new ListProcess($"목록\t{C}\t셋째\n목록\t{D}\t넷째\n");

        var result = session.AddYouTubeLinks(
            $"https://youtu.be/{A}\nhttps://youtu.be/{B}\nhttps://www.youtube.com/playlist?list={Playlist}",
            "yt-dlp.exe",
            process);

        Assert.True(result.Success);
        Assert.Equal(3, result.Added);
        Assert.Equal([A, B, C, D], session.YouTubeList.Items.Select(item => item.Id));
        Assert.Equal("첫 영상", session.YouTubeList.Items[0].Title);
        Assert.Equal(1, process.Calls);

        var reopened = new PlaybackSession(new FakeMediaEngine(), workspace.Data, ytdlpResolver: () => "yt-dlp.exe");
        Assert.Equal([A, B, C, D], reopened.YouTubeList.Items.Select(item => item.Id));
    }

    [Fact]
    public void Adding_text_without_links_changes_nothing()
    {
        using var workspace = new TempWorkspace();
        var session = new PlaybackSession(new FakeMediaEngine(), workspace.Data, ytdlpResolver: () => "yt-dlp.exe");

        var result = session.AddYouTubeLinks("링크 없음", "yt-dlp.exe", new ListProcess(""));

        Assert.False(result.Success);
        Assert.Equal(YouTubeListSave.NoLinks, result.Status);
        Assert.Empty(session.YouTubeList.Items);
    }

    [Fact]
    public void A_playlist_that_cannot_be_read_still_adds_the_videos_named_directly()
    {
        using var workspace = new TempWorkspace();
        var session = new PlaybackSession(new FakeMediaEngine(), workspace.Data, ytdlpResolver: () => null);

        var result = session.AddYouTubeLinks(
            $"https://youtu.be/{A} https://www.youtube.com/playlist?list={Playlist}",
            null,
            new ListProcess(""));

        Assert.True(result.Success);
        Assert.Equal(1, result.Added);
        Assert.False(string.IsNullOrEmpty(result.Status));
        Assert.Equal([A], session.YouTubeList.Items.Select(item => item.Id));
    }

    [Fact]
    public void Links_already_listed_are_reported_and_are_not_a_failed_paste()
    {
        using var workspace = new TempWorkspace();
        var session = new PlaybackSession(new FakeMediaEngine(), workspace.Data, ytdlpResolver: () => null);

        var first = session.AddYouTubeLinks($"https://youtu.be/{A}", null, new ListProcess(""));
        Assert.Equal(1, first.Added);
        Assert.Equal("", first.Status);

        var again = session.AddYouTubeLinks($"https://youtu.be/{A}", null, new ListProcess(""));
        Assert.True(again.Success);
        Assert.Equal(0, again.Added);
        Assert.Equal(YouTubeListSave.AlreadyListed, again.Status);
        Assert.True(YouTubeListSave.IsDuplicateNote(again.Status));

        var mixed = session.AddYouTubeLinks($"https://youtu.be/{A} https://youtu.be/{B}", null, new ListProcess(""));
        Assert.Equal(1, mixed.Added);
        Assert.Equal("이미 있는 1개는 건너뛰었습니다.", mixed.Status);
        Assert.True(YouTubeListSave.IsDuplicateNote(mixed.Status));
        Assert.False(YouTubeListSave.IsDuplicateNote(YouTubeListSave.ListFull));
    }

    [Fact]
    public void A_listed_video_that_ends_opens_the_next_one_and_the_run_stops_after_the_last()
    {
        using var workspace = new TempWorkspace();
        var engine = new FakeMediaEngine { Duration = 50 };
        var session = ListedSession(workspace, engine, A, B, C);
        var t0 = DateTimeOffset.Parse("2026-01-01T00:00:00Z");

        Assert.True(session.OpenUrl(YouTubeUrl.WatchUrl(A)).Success);

        engine.Seek(50);
        session.Tick(t0);
        Assert.True(session.AutoNextOffer.Pending);
        Assert.Equal(YouTubeUrl.WatchUrl(B), session.AutoNextOffer.NextPath);
        session.Tick(t0.AddSeconds(4));
        // A list of videos has no episodes.
        Assert.Equal("1초 뒤 다음 영상", session.Shell.NextEpisode.Label);
        Assert.Contains("다음 영상을", session.Shell.NextEpisode.SpokenName, StringComparison.Ordinal);
        Assert.Equal(YouTubeUrl.WatchUrl(A), session.Current!.Value.Path);
        session.Tick(t0.AddSeconds(6));
        Assert.Equal(YouTubeUrl.WatchUrl(B), session.Current!.Value.Path);

        var t1 = t0.AddMinutes(1);
        engine.Seek(50);
        session.Tick(t1);
        session.Tick(t1.AddSeconds(6));
        Assert.Equal(YouTubeUrl.WatchUrl(C), session.Current!.Value.Path);

        var t2 = t1.AddMinutes(1);
        engine.Seek(50);
        session.Tick(t2);
        session.Tick(t2.AddSeconds(6));
        Assert.False(session.AutoNextOffer.Pending);
        Assert.Equal(YouTubeUrl.WatchUrl(C), session.Current!.Value.Path);
    }

    [Fact]
    public void A_youtube_video_reads_as_loading_until_it_has_played_and_never_while_paused()
    {
        using var workspace = new TempWorkspace();
        var engine = new FakeMediaEngine { Duration = 50 };
        var session = ListedSession(workspace, engine, A, B);

        Assert.True(session.OpenUrl(YouTubeUrl.WatchUrl(A)).Success);
        Assert.True(session.IsLoadingStream);

        engine.Seek(3);
        Assert.False(session.IsLoadingStream);

        engine.Seek(0);
        session.PlayPause();
        Assert.False(session.IsLoadingStream);
    }

    [Fact]
    public void Cancelling_inside_the_window_keeps_the_ended_video()
    {
        using var workspace = new TempWorkspace();
        var engine = new FakeMediaEngine { Duration = 50 };
        var session = ListedSession(workspace, engine, A, B);
        var t0 = DateTimeOffset.Parse("2026-01-01T00:00:00Z");
        session.OpenUrl(YouTubeUrl.WatchUrl(A));

        engine.Seek(50);
        session.Tick(t0);
        session.CancelAutoNext();
        session.Tick(t0.AddSeconds(6));

        Assert.Equal(YouTubeUrl.WatchUrl(A), session.Current!.Value.Path);
    }

    [Fact]
    public void A_video_that_is_not_in_the_list_or_with_auto_next_off_does_not_advance()
    {
        using var workspace = new TempWorkspace();
        var engine = new FakeMediaEngine { Duration = 50 };
        var session = ListedSession(workspace, engine, A, B);
        var t0 = DateTimeOffset.Parse("2026-01-01T00:00:00Z");

        session.OpenUrl(YouTubeUrl.WatchUrl(Unlisted));
        engine.Seek(50);
        session.Tick(t0);
        session.Tick(t0.AddSeconds(6));
        Assert.False(session.AutoNextOffer.Pending);
        Assert.Equal(YouTubeUrl.WatchUrl(Unlisted), session.Current!.Value.Path);

        session.OpenUrl(YouTubeUrl.WatchUrl(A));
        session.AutoNext = false;
        engine.Seek(50);
        session.Tick(t0.AddMinutes(1));
        session.Tick(t0.AddMinutes(1).AddSeconds(6));
        Assert.Equal(YouTubeUrl.WatchUrl(A), session.Current!.Value.Path);
    }

    [Fact]
    public void Next_and_previous_follow_the_list()
    {
        using var workspace = new TempWorkspace();
        var engine = new FakeMediaEngine { Duration = 50 };
        var session = ListedSession(workspace, engine, A, B, C);

        session.OpenUrl(YouTubeUrl.WatchUrl(B));
        session.Tick(DateTimeOffset.Parse("2026-01-01T00:00:00Z"));
        Assert.True(session.Shell.Transport.HasNext);
        Assert.True(session.Shell.Transport.HasPrevious);
        session.PlayNextEpisode();
        Assert.Equal(YouTubeUrl.WatchUrl(C), session.Current!.Value.Path);
        session.PlayPreviousEpisode();
        Assert.Equal(YouTubeUrl.WatchUrl(B), session.Current!.Value.Path);
    }

    [Fact]
    public void A_failed_open_stops_the_countdown_instead_of_retrying()
    {
        using var workspace = new TempWorkspace();
        var engine = new FakeMediaEngine { Duration = 50 };
        string? ytdlp = "yt-dlp.exe";
        var session = new PlaybackSession(engine, workspace.Data, ytdlpResolver: () => ytdlp);
        session.YouTubeList.Replace(null, [new YouTubeListItem(A, A), new YouTubeListItem(B, B)]);
        session.OpenUrl(YouTubeUrl.WatchUrl(A));
        var t0 = DateTimeOffset.Parse("2026-01-01T00:00:00Z");

        engine.Seek(50);
        session.Tick(t0);
        Assert.True(session.AutoNextOffer.Pending);
        ytdlp = null;
        session.Tick(t0.AddSeconds(6));

        Assert.False(session.AutoNextOffer.Pending);
        Assert.Equal(YouTubeUrl.WatchUrl(A), session.Current!.Value.Path);
    }


    private static PlaybackSession ListedSession(TempWorkspace workspace, FakeMediaEngine engine, params string[] ids)
    {
        var session = new PlaybackSession(engine, workspace.Data, ytdlpResolver: () => "yt-dlp.exe");
        session.YouTubeList.Replace(null, ids.Select(id => new YouTubeListItem(id, id)).ToList());
        return session;
    }

    private sealed class ListProcess(string output) : IYouTubeTextProcess
    {
        public int Calls { get; private set; }

        public (int ExitCode, string Output) Run(string executable, IReadOnlyList<string> arguments)
        {
            Calls++;
            return (0, output);
        }
    }
}
