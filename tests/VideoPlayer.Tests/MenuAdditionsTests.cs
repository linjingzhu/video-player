using VideoPlayer.Core.Shell;

namespace VideoPlayer.Tests;

// Answers: are the three things evaluators could not find or use now in the 보기 menu, each with a reason when it does nothing?
// (e2, e3, e1: no stop and no way to the YouTube list while a video plays, a 자막 표시 switch that is "on" for a YouTube picture
// that never shows subtitles.) How the rows look is checked on the running app; this pins that they exist and where.
public class MenuAdditionsTests
{
    [Fact]
    public void Play_and_stop_are_the_first_rows_of_the_menu_and_follow_the_order_table()
    {
        var xaml = RepoSources.Read(Path.Combine("src", "VideoPlayer.App", "MainWindow.xaml"));
        var first = xaml.IndexOf("<MenuItem", xaml.IndexOf("<ContextMenu ", StringComparison.Ordinal), StringComparison.Ordinal);
        Assert.StartsWith("<MenuItem Tag=\"playPause\" Header=\"재생\"", xaml[first..], StringComparison.Ordinal);
        first = xaml.IndexOf("<MenuItem", first + 1, StringComparison.Ordinal);
        Assert.StartsWith("<MenuItem Tag=\"stop\" Header=\"정지\" Click=\"Stop_Click\"", xaml[first..], StringComparison.Ordinal);
        Assert.True(MenuOrder.Rank("stop", 0) < MenuOrder.Rank("파일 열기…", 0));
        Assert.True(MenuOrder.Rank("sep:stop", 0) < MenuOrder.Rank("파일 열기…", 0));

        var code = RepoSources.MainWindowCode();
        Assert.Contains("SetMenuEnabled(menu, \"stop\", _session.Current is not null);", code, StringComparison.Ordinal);
        var reasons = RepoSources.Read(Path.Combine("src", "VideoPlayer.App", "MenuReasons.cs"));
        Assert.Contains("(\"stop\", \"\")", reasons, StringComparison.Ordinal);
        Assert.Contains("\"stop\" => OpenVideoFirst", reasons, StringComparison.Ordinal);
    }

    [Fact]
    public void The_YouTube_list_has_a_top_level_row_and_no_second_copy_in_the_submenu()
    {
        var xaml = RepoSources.Read(Path.Combine("src", "VideoPlayer.App", "MainWindow.xaml"));
        Assert.Contains("<MenuItem Tag=\"youtubeList\" Header=\"유튜브 목록 열기…\" Click=\"YouTubeListSheet_Click\"", xaml, StringComparison.Ordinal);
        Assert.True(MenuOrder.Rank("youtubeList", 0) > MenuOrder.Rank("폴더 열기", 0));
        Assert.True(MenuOrder.Rank("youtubeList", 0) < MenuOrder.Rank("youtube", 0));

        var submenu = RepoSources.Read(Path.Combine("src", "VideoPlayer.App", "YouTubeListMenu.cs"));
        Assert.DoesNotContain("youtube-open-sheet", submenu, StringComparison.Ordinal);
    }

    [Fact]
    public void Captions_are_not_offered_as_a_switch_for_a_YouTube_picture_and_V_says_why()
    {
        var code = RepoSources.MainWindowCode();
        Assert.Contains("SetMenuEnabled(menu, \"captions\", !_session.IsYouTube);", code, StringComparison.Ordinal);
        Assert.Contains("CaptionsOn && !_session.IsYouTube", code, StringComparison.Ordinal);

        var at = code.IndexOf("case Key.V when", StringComparison.Ordinal);
        Assert.True(at > 0);
        var branch = code[at..Math.Min(code.Length, at + 700)];
        Assert.Contains("_session.IsYouTube", branch, StringComparison.Ordinal);
        Assert.Contains("UiCopy.CaptionsNotOnYouTube", branch, StringComparison.Ordinal);

        var reasons = RepoSources.Read(Path.Combine("src", "VideoPlayer.App", "MenuReasons.cs"));
        Assert.Contains("(\"captions\", \"V\")", reasons, StringComparison.Ordinal);
        Assert.Contains("\"captions\" => \"유튜브는 자막 불가\"", reasons, StringComparison.Ordinal);
    }
}
