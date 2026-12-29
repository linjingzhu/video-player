using VideoPlayer.Core.Playback;
using VideoPlayer.Core.Shell;

namespace VideoPlayer.Tests;

public class YouTubeListTests
{
    private const string Id = "abcdeFGHI_1";
    private const string Playlist = "PLzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzz";
    private const string Watch = "https://www.youtube.com/watch?v=abcdeFGHI_1&list=" + Playlist;
    private const string OnlyVideo = "https://youtu.be/abcdeFGHI_1";
    private const string Exe = "yt-dlp.exe";

    [Fact]
    public void Playlist_id_is_separate_from_the_video_id()
    {
        Assert.Equal(Playlist, YouTubeUrl.TryGetPlaylistId(Watch));
        Assert.Equal(Id, YouTubeUrl.TryGetVideoId(Watch));
        Assert.Equal(Playlist, YouTubeUrl.TryGetPlaylistId("https://www.youtube.com/playlist?list=" + Playlist));
        Assert.Null(YouTubeUrl.TryGetVideoId("https://www.youtube.com/playlist?list=" + Playlist));
        Assert.Null(YouTubeUrl.TryGetPlaylistId(OnlyVideo));
    }

    [Fact]
    public void Playlist_arguments_list_every_video_without_credentials()
    {
        var arguments = YouTubeListSave.PlaylistArguments(Watch);

        Assert.Equal(
            ["--ignore-config", "--flat-playlist", "--no-warnings", "--encoding", "utf-8", "--print", "%(playlist_title)s\t%(id)s\t%(title)s", Watch],
            arguments);
        Assert.DoesNotContain(arguments, argument =>
            argument.Contains("no-playlist", StringComparison.Ordinal)
            || argument.Contains("cookie", StringComparison.OrdinalIgnoreCase)
            || argument.Contains("username", StringComparison.OrdinalIgnoreCase)
            || argument.Contains("password", StringComparison.OrdinalIgnoreCase)
            || argument.Contains("netrc", StringComparison.OrdinalIgnoreCase)
            || argument.Contains("add-header", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Parsed_rows_keep_playlist_order_and_skip_bad_ids()
    {
        var output = """
            여름 목록	abcdeFGHI_1	첫 영상
            여름 목록	abcdeFGHI_2	둘째 영상
            여름 목록	short	버림
            여름 목록	abcdeFGHI_1	중복
            """;

        var (title, items) = YouTubeListSave.Parse(output);

        Assert.Equal("여름 목록", title);
        Assert.Equal(["abcdeFGHI_1", "abcdeFGHI_2"], items.Select(item => item.Id).ToArray());
        Assert.Equal("첫 영상", items[0].Title);
    }

    [Fact]
    public void Single_video_is_added_without_calling_yt_dlp()
    {
        using var workspace = new TempWorkspace();
        var session = new PlaybackSession(new FakeMediaEngine(), workspace.Data);
        var process = new RecordingTextProcess();

        var result = session.SaveYouTubeList(OnlyVideo, "바다", "yt-dlp.exe", process);

        Assert.True(result.Success);
        Assert.Equal(0, process.Calls);
        Assert.Equal(Id, session.YouTubeList.Items[0].Id);
        Assert.Equal("바다", session.YouTubeList.Items[0].Title);

        var again = new PlaybackSession(new FakeMediaEngine(), workspace.Data);
        Assert.Equal("바다", again.YouTubeList.Items[0].Title);
    }

    [Fact]
    public void A_playlist_url_is_added_behind_what_was_already_saved()
    {
        using var workspace = new TempWorkspace();
        var session = new PlaybackSession(new FakeMediaEngine(), workspace.Data);
        session.SaveYouTubeList(OnlyVideo, "하나", Exe, new RecordingTextProcess());
        session.SaveYouTubeList("https://youtu.be/abcdeFGHI_9", "아홉", Exe, new RecordingTextProcess());
        var process = new RecordingTextProcess
        {
            Output = "여름 목록\tabcdeFGHI_2\t둘째\n여름 목록\tabcdeFGHI_1\t다른 제목\n여름 목록\tabcdeFGHI_3\t셋째\n"
        };

        var result = session.SaveYouTubeList(Watch, "불러오는 중…", Exe, process);

        Assert.True(result.Success);
        Assert.Equal(UiCopy.YouTubeListSaved, result.Status);
        Assert.Equal(Watch, process.Arguments![^1]);
        string[] kept = ["abcdeFGHI_1", "abcdeFGHI_9", "abcdeFGHI_2", "abcdeFGHI_3"];
        Assert.Equal(kept, session.YouTubeList.Items.Select(item => item.Id).ToArray());
        Assert.Equal("하나", session.YouTubeList.Items[0].Title);

        var again = new PlaybackSession(new FakeMediaEngine(), workspace.Data);
        Assert.Equal(kept, again.YouTubeList.Items.Select(item => item.Id).ToArray());
    }

    [Fact]
    public void Adding_what_is_already_listed_changes_nothing_and_says_so()
    {
        var store = new YouTubeListStore();
        store.Add(Id, "하나", front: false);
        store.Add("abcdeFGHI_2", "둘", front: false);
        var before = store.Items.ToList();

        var video = YouTubeListSave.Save(store, OnlyVideo, "하나", Exe, new RecordingTextProcess());
        var playlist = YouTubeListSave.Save(store, Watch, null, Exe, new RecordingTextProcess { Output = "목록\tabcdeFGHI_2\t둘\n" });

        foreach (var result in new[] { video, playlist })
        {
            Assert.True(result.Success);
            Assert.Equal(YouTubeListSave.AlreadyListed, result.Status);
        }

        Assert.Equal(before, store.Items);
    }

    [Fact]
    public void A_playlist_fills_in_a_title_that_was_missing_and_it_is_saved_even_when_no_video_is_new()
    {
        using var workspace = new TempWorkspace();
        var session = new PlaybackSession(new FakeMediaEngine(), workspace.Data);
        session.AddYouTubeLinks(OnlyVideo, null, new RecordingTextProcess());
        Assert.Equal(Id, session.YouTubeList.Items[0].Title);

        var result = session.AddYouTubeLinks(
            "https://www.youtube.com/playlist?list=" + Playlist,
            Exe,
            new RecordingTextProcess { Output = $"목록\t{Id}\t이제 아는 제목\n" });

        Assert.Equal(0, result.Added);
        Assert.Equal("이제 아는 제목", Assert.Single(new PlaybackSession(new FakeMediaEngine(), workspace.Data).YouTubeList.Items).Title);
    }

    [Fact]
    public void A_full_list_loses_nothing_and_the_answer_says_that_it_is_full()
    {
        var full = Filled(YouTubeListStore.MaxItems);
        var before = full.Items.ToList();
        var refused = YouTubeListSave.Save(full, OnlyVideo, "하나", Exe, new RecordingTextProcess());
        Assert.False(refused.Success);
        Assert.Equal(YouTubeListSave.ListFull, refused.Status);
        Assert.Equal(before, full.Items);

        var nearly = Filled(YouTubeListStore.MaxItems - 1);
        var cut = YouTubeListSave.Save(nearly, Watch, null, Exe, new RecordingTextProcess { Output = "목록\tabcdeFGHI_2\t둘\n목록\tabcdeFGHI_3\t셋\n" });
        Assert.True(cut.Success);
        Assert.Equal($"{UiCopy.YouTubeListSaved} {YouTubeListSave.ListFull}", cut.Status);
        Assert.Equal(YouTubeListStore.MaxItems, nearly.Items.Count);
        Assert.Equal("abcdeFGHI_2", nearly.Items[^1].Id);
    }

    [Fact]
    public void A_playlist_longer_than_the_list_is_reported_as_cut()
    {
        var output = string.Concat(Enumerable.Range(0, YouTubeListStore.MaxItems + 5).Select(i => $"긴 목록\tlong0000{i:000}\t영상 {i}\n"));
        var store = new YouTubeListStore();

        var result = YouTubeListSave.Save(store, Watch, null, Exe, new RecordingTextProcess { Output = output });

        Assert.True(result.Success);
        Assert.Equal($"{UiCopy.YouTubeListSaved} {YouTubeListSave.ListFull}", result.Status);
        Assert.Equal(YouTubeListStore.MaxItems, store.Items.Count);
    }

    [Fact]
    public void A_playlist_that_cannot_be_loaded_is_not_called_a_video_that_cannot_be_opened()
    {
        var store = new YouTubeListStore();

        var result = YouTubeListSave.Save(store, Watch, null, Exe, new RecordingTextProcess { ExitCode = 1 });

        Assert.False(result.Success);
        Assert.StartsWith("재생목록을 불러올 수 없습니다.", result.Status);
        Assert.Empty(store.Items);
    }

    [Fact]
    public void A_playlist_names_an_empty_list_and_never_renames_one_with_videos()
    {
        var store = new YouTubeListStore();
        YouTubeListSave.Save(store, Watch, null, Exe, new RecordingTextProcess { Output = "여름 목록\tabcdeFGHI_2\t둘\n" });
        Assert.Equal("여름 목록", store.Title);

        YouTubeListSave.Save(store, Watch, null, Exe, new RecordingTextProcess { Output = "겨울 목록\tabcdeFGHI_3\t셋\n" });
        Assert.Equal("여름 목록", store.Title);
        Assert.Equal(2, store.Items.Count);
    }

    [Fact]
    public void A_row_shows_the_title_as_it_is_or_says_why_there_is_none()
    {
        var untitled = new YouTubeListItem(Id, Id);
        Assert.Equal($"제목 불러오는 중… ({Id})", YouTubeListSave.DisplayTitle(untitled, loading: true));
        Assert.Equal($"제목 없음 ({Id})", YouTubeListSave.DisplayTitle(untitled));

        // A video title is not a file name: nothing in it is replaced.
        const string title = "왜? 1/2: \"_끝_\" | <3";
        Assert.Equal(title, YouTubeListSave.DisplayTitle(new YouTubeListItem(Id, title), loading: true));
    }

    [Fact]
    public void The_saved_list_submenu_shows_the_end_of_the_list_where_the_video_just_added_is()
    {
        var store = Filled(YouTubeListSave.MenuRows + 3);
        store.Add(Id, "방금 추가한 영상", front: false);

        var shown = YouTubeListSave.MenuItems(store.Items);

        Assert.Equal(store.Items.Skip(4), shown);
        Assert.Equal(YouTubeListSave.MenuRows, shown.Count);
        Assert.Equal(Id, shown[^1].Id);
        Assert.Equal(["영상 0", "영상 1"], YouTubeListSave.MenuItems(Filled(2).Items).Select(item => item.Title));
    }

    [Fact]
    public void The_saved_list_submenu_shows_titles_as_they_are_and_counts_the_rows_it_leaves_out()
    {
        Assert.Equal("외 185개 · 유튜브 목록 열기…에서 모두 보기", YouTubeListSave.MoreLabel(YouTubeListStore.MaxItems));

        // The videos left out come before those shown, and so does the row that counts them.
        var menu = RepoSources.Read(Path.Combine("src", "VideoPlayer.App", "YouTubeListMenu.cs"));
        var more = menu.IndexOf("if (_session.YouTubeList.Items.Count > YouTubeListSave.MenuRows)", StringComparison.Ordinal);
        Assert.True(more > 0 && more < menu.IndexOf("foreach (var item in YouTubeListSave.MenuItems(_session.YouTubeList.Items))", StringComparison.Ordinal));
        Assert.Contains("Header = YouTubeListSave.MoreLabel(_session.YouTubeList.Items.Count), IsEnabled = false", menu, StringComparison.Ordinal);

        // As every list of names in a menu: a long title is cut in the middle, and the whole of it can still be read and heard.
        Assert.Contains("ShellMenuHooks.ListName(entry, YouTubeListSave.DisplayTitle(item));", menu, StringComparison.Ordinal);
        Assert.DoesNotContain("FileNameSanitizer", menu, StringComparison.Ordinal);
    }

    [Fact]
    public void The_menu_row_the_notice_and_the_README_use_the_same_words()
    {
        var xaml = RepoSources.Read(Path.Combine("src", "VideoPlayer.App", "MainWindow.xaml"));
        Assert.Contains($"Tag=\"youtubeListSave\" Header=\"{YouTubeListSave.MenuHeader}\"", xaml, StringComparison.Ordinal);
        Assert.StartsWith(YouTubeListSave.MenuHeader, UiCopy.YouTubeListSaved, StringComparison.Ordinal);

        var readme = RepoSources.Read("README.md");
        Assert.Contains($"**{YouTubeListSave.MenuHeader}**", readme, StringComparison.Ordinal);
        Assert.DoesNotContain("영상 목록 저장", readme, StringComparison.Ordinal);
    }

    [Fact]
    public void Missing_yt_dlp_does_not_replace_a_playlist()
    {
        using var workspace = new TempWorkspace();
        var session = new PlaybackSession(new FakeMediaEngine(), workspace.Data);
        var process = new RecordingTextProcess();

        var result = session.SaveYouTubeList("https://www.youtube.com/playlist?list=" + Playlist, null, null, process);

        Assert.False(result.Success);
        Assert.Equal(UiCopy.YtDlpRequired, result.Status);
        Assert.Equal(0, process.Calls);
        Assert.Empty(session.YouTubeList.Items);
    }

    private static YouTubeListStore Filled(int count)
    {
        var store = new YouTubeListStore();
        for (var i = 0; i < count; i++)
        {
            store.Add($"full0000{i:000}", $"영상 {i}", front: false);
        }

        Assert.Equal(count, store.Items.Count);
        return store;
    }

    private sealed class RecordingTextProcess : IYouTubeTextProcess
    {
        public string Output { get; init; } = "";

        public int ExitCode { get; init; }

        public int Calls { get; private set; }

        public IReadOnlyList<string>? Arguments { get; private set; }

        public (int ExitCode, string Output) Run(string executable, IReadOnlyList<string> arguments)
        {
            Calls++;
            Arguments = arguments;
            return (ExitCode, Output);
        }
    }
}
