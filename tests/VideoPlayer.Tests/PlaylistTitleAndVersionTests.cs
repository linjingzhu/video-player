using System.Text.RegularExpressions;
using VideoPlayer.Core.Playback;
using VideoPlayer.Core.Shell;

namespace VideoPlayer.Tests;

public class PlaylistTitleAndVersionTests
{
    private const string Url = "https://www.youtube.com/watch?v=dQw4w9WgXcQ&t=5";
    private const string Id = "dQw4w9WgXcQ";

    private static PlaybackSession Session(TempWorkspace workspace, FakeMediaEngine engine)
        => new(engine, workspace.Data, ytdlpResolver: () => "yt-dlp.exe");

    [Fact]
    public void A_youtube_row_shows_the_title_and_keeps_it_after_a_restart()
    {
        using var workspace = new TempWorkspace();
        var engine = new FakeMediaEngine { Duration = 400 };
        var session = Session(workspace, engine);
        Assert.True(session.OpenUrl(Url).Success);
        Assert.Equal(UiCopy.YouTubeLoadingTitle, session.UrlLabel(Url));

        engine.MediaTitle = "watch?v=" + Id;
        Assert.Equal(UiCopy.YouTubeLoadingTitle, session.UrlLabel(Url));

        engine.MediaTitle = " 제목 하나 ";
        engine.Seek(100);
        session.Checkpoint("test");
        Assert.Equal("제목 하나", session.UrlLabel(Url));

        // A reload reports no title for a moment; the known one stays, on screen and on disk.
        engine.MediaTitle = null;
        session.Checkpoint("test");
        Assert.Equal("제목 하나", session.UrlLabel(Url));

        var restarted = Session(workspace, new FakeMediaEngine());
        Assert.Equal("제목 하나", restarted.Shell.Sidebar.Resume!.Label);
    }

    [Fact]
    public void An_address_fragment_is_never_shown_or_saved_as_the_title()
    {
        const string search = "https://www.youtube.com/watch?v=dQw4w9WgXcQ&pp=ygUEdGVzdA%3D%3D";
        Assert.False(YouTubeTitle.IsResolved("watch?v=dQw4w9WgXcQ&pp=ygUEdGVzdA==", search));
        Assert.False(YouTubeTitle.IsResolved("dQw4w9WgXcQ?si=a=b", "https://youtu.be/dQw4w9WgXcQ?si=a%3Db"));
        Assert.True(YouTubeTitle.IsResolved("100% watch?", search));

        using var workspace = new TempWorkspace();
        var engine = new FakeMediaEngine { Duration = 400 };
        var session = Session(workspace, engine);
        session.OpenUrl(search);
        engine.MediaTitle = "watch?v=dQw4w9WgXcQ&pp=ygUEdGVzdA==";
        engine.Seek(50);
        session.Checkpoint("test");
        Assert.Null(session.Resume.Continue!.Title);
    }

    [Fact]
    public void A_failed_open_does_not_lend_its_name_to_the_video_before()
    {
        using var workspace = new TempWorkspace();
        var engine = new FakeMediaEngine { Duration = 400, MediaTitle = null };
        var session = Session(workspace, engine);
        session.OpenUrl(Url);
        engine.MediaTitle = "진짜 제목";
        engine.Seek(50);
        session.Checkpoint("test");

        engine.FailOpen = true;
        session.Open(workspace.File("broken.mp4", [1]));
        engine.MediaTitle = "broken.mp4";

        Assert.Equal("진짜 제목", session.UrlLabel(Url));
    }

    [Fact]
    public void Another_video_never_gets_the_title_of_the_one_before()
    {
        using var workspace = new TempWorkspace();
        var engine = new FakeMediaEngine { Duration = 400 };
        var session = Session(workspace, engine);
        session.OpenUrl(Url);
        engine.MediaTitle = "첫 영상";
        engine.Seek(100);
        const string next = "https://youtu.be/aaaaaaaaaaa";
        session.OpenUrl(next);
        engine.Seek(50);
        session.Checkpoint("test");

        Assert.Equal(UiCopy.YouTubeLoadingTitle, session.UrlLabel(next));
        Assert.Equal(UiCopy.YouTubeUnknownTitle, session.UrlLabel(Url));
        Assert.Null(session.Resume.Continue!.Title);
    }

    [Fact]
    public void An_old_resume_file_without_a_title_reads_as_a_youtube_video_and_the_saved_list_can_name_it()
    {
        using var workspace = new TempWorkspace();
        File.WriteAllText(Path.Combine(workspace.Data, "resume.json"),
            $$"""{"entries":[{"key":"{{Id}}","path":"{{Url}}","size":0,"positionSeconds":9}],"continue":{"path":"{{Url}}","size":0,"positionSeconds":9,"key":"{{Id}}" } }""");
        Assert.Equal(UiCopy.YouTubeUnknownTitle, Session(workspace, new FakeMediaEngine()).Shell.Sidebar.Resume!.Label);

        var session = Session(workspace, new FakeMediaEngine());
        session.YouTubeList.Add(Id, "목록의 제목");
        Assert.Equal("목록의 제목", session.UrlLabel(Url));
        Assert.Equal("clip.mp4", session.UrlLabel("https://example.com/a/clip.mp4"));
    }

    [Theory]
    [InlineData("0.5.0+1e3fefb77aa4fcf9d30f55839bf4af8a30faef91", "버전 0.5.0 (1e3fefb)")]
    [InlineData("0.5.0-rc1", "버전 0.5.0-rc1")]
    [InlineData("0.5.0+x", "버전 0.5.0")]
    [InlineData(null, "")]
    public void The_version_is_the_number_and_the_commit(string? informational, string shown)
        => Assert.Equal(shown, AppVersion.Format(informational));

    [Fact]
    public void The_build_has_a_real_version_and_a_release_takes_it_from_the_tag()
    {
        var declared = Regex.Match(RepoSources.Read("Directory.Build.props"), @"<Version>([0-9]+\.[0-9]+\.[0-9]+)</Version>");
        Assert.True(declared.Success);
        // The build carries the number that is written there, not one of its own.
        Assert.StartsWith($"버전 {declared.Groups[1].Value}", AppVersion.Of(typeof(AppVersion).Assembly), StringComparison.Ordinal);
        var script = RepoSources.Read("scripts/package-release.ps1");
        Assert.Equal(2, Regex.Matches(script, "publish .*@versionArgs").Count);
        Assert.Contains("VersionText.Text = AppVersion.Of(", RepoSources.Read("src/VideoPlayer.App/ShortcutsDialog.xaml.cs"), StringComparison.Ordinal);
    }
}
