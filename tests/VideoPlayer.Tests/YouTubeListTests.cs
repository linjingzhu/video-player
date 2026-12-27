using VideoPlayer.Core.Playback;
using VideoPlayer.Core.Shell;

namespace VideoPlayer.Tests;

public class YouTubeListTests
{
    private const string Id = "abcdeFGHI_1";
    private const string Playlist = "PLzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzz";
    private const string Watch = "https://www.youtube.com/watch?v=abcdeFGHI_1&list=" + Playlist;
    private const string OnlyVideo = "https://youtu.be/abcdeFGHI_1";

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
    public void Playlist_url_replaces_the_saved_list()
    {
        using var workspace = new TempWorkspace();
        var session = new PlaybackSession(new FakeMediaEngine(), workspace.Data);
        session.SaveYouTubeList(OnlyVideo, "하나", "yt-dlp.exe", new RecordingTextProcess());
        var process = new RecordingTextProcess
        {
            Output = "여름 목록\tabcdeFGHI_2\t둘째\n여름 목록\tabcdeFGHI_3\t셋째\n"
        };

        var result = session.SaveYouTubeList(Watch, "불러오는 중…", "yt-dlp.exe", process);

        Assert.True(result.Success);
        Assert.Equal(Watch, process.Arguments![^1]);
        Assert.Equal(["abcdeFGHI_2", "abcdeFGHI_3"], session.YouTubeList.Items.Select(item => item.Id).ToArray());
        Assert.DoesNotContain(session.YouTubeList.Items, item => item.Id == Id);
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

    private sealed class RecordingTextProcess : IYouTubeTextProcess
    {
        public string Output { get; init; } = "";

        public int Calls { get; private set; }

        public IReadOnlyList<string>? Arguments { get; private set; }

        public (int ExitCode, string Output) Run(string executable, IReadOnlyList<string> arguments)
        {
            Calls++;
            Arguments = arguments;
            return (0, Output);
        }
    }
}
