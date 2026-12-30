using System.Xml.Linq;
using VideoPlayer.Core.Media;
using VideoPlayer.Core.Playback;
using VideoPlayer.Core.Shell;
using VideoPlayer.Core.Subtitles;

namespace VideoPlayer.Tests;

/// <summary>A subtitle file the viewer drops or chooses: any name, any folder.</summary>
public class SubtitleFileTests
{
    private const string Line = "1\n00:00:00,000 --> 00:00:09,000\n안녕\n";

    private static string Subtitle(TempWorkspace workspace, string name, string text = Line)
    {
        var path = Path.Combine(Directory.CreateDirectory(Path.Combine(workspace.Root, "받은 파일")).FullName, name);
        File.WriteAllText(path, text);
        return path;
    }

    private static PlaybackSession Playing(TempWorkspace workspace)
    {
        var session = new PlaybackSession(new FakeMediaEngine(), workspace.Data);
        session.Open(workspace.File("드라마.mkv", [1]));
        return session;
    }

    [Fact]
    public void A_file_of_another_name_and_folder_joins_the_list_of_the_video_and_can_be_chosen()
    {
        using var workspace = new TempWorkspace();
        var own = Path.Combine(workspace.Root, "드라마.ko.srt");
        File.WriteAllText(own, Line);
        var session = Playing(workspace);
        var first = Subtitle(workspace, "자막 최종본.srt", Line.Replace("안녕", "최종", StringComparison.Ordinal));
        var second = Subtitle(workspace, "eng_sub.smi");

        Assert.Equal(first, session.AddSubtitleFile(first));
        Assert.Equal(second, session.AddSubtitleFile(second));
        Assert.Equal(first, session.AddSubtitleFile(first));
        Assert.Equal(own, session.AddSubtitleFile(own));
        Assert.Equal([own, first, second], session.Shell.Subtitles.AvailablePaths);

        // It is offered, not shown: only the player knows whether it can read the file.
        Assert.Equal(own, session.Shell.Subtitles.PrimaryPath);
        session.SelectPrimarySubtitle(first);
        Assert.Equal("최종", Assert.Single(session.Cues).Text);

        // Opening the sheet looks at the folder again and keeps what was added.
        session.OpenSubtitleSheet();
        Assert.Equal(first, session.Shell.Subtitles.PrimaryPath);
        Assert.Equal(3, session.Shell.Subtitles.AvailablePaths.Count);
    }

    [Fact]
    public void It_belongs_to_the_video_it_was_added_to()
    {
        using var workspace = new TempWorkspace();
        var session = Playing(workspace);
        session.AddSubtitleFile(Subtitle(workspace, "자막.srt"));
        Assert.Single(session.Shell.Subtitles.AvailablePaths);

        session.Open(workspace.File("영화.mkv", [1, 2]));
        Assert.Empty(session.Shell.Subtitles.AvailablePaths);
    }

    [Fact]
    public void A_file_the_player_cannot_read_leaves_the_list_and_the_own_files_stay()
    {
        using var workspace = new TempWorkspace();
        var own = Path.Combine(workspace.Root, "드라마.srt");
        File.WriteAllText(own, Line);
        var session = Playing(workspace);
        var broken = Subtitle(workspace, "깨진 파일.srt", "");
        session.AddSubtitleFile(broken);

        session.ForgetSubtitleFile(broken);
        session.ForgetSubtitleFile(own);

        Assert.Equal([own], session.Shell.Subtitles.AvailablePaths);
        Assert.Equal(own, session.Shell.Subtitles.PrimaryPath);
    }

    [Fact]
    public void What_cannot_be_used_says_why()
    {
        using var workspace = new TempWorkspace();
        var file = Subtitle(workspace, "자막.srt");
        var session = new PlaybackSession(new FakeMediaEngine(), workspace.Data, ytdlpResolver: () => "yt-dlp.exe");

        Assert.Null(session.AddSubtitleFile(file));
        Assert.Equal(UiCopy.SubtitleNeedsVideo, session.Shell.Status.Text);

        session.Open(workspace.File("드라마.mkv", [1]));
        Assert.Null(session.AddSubtitleFile(Subtitle(workspace, "자막.ass")));
        Assert.Equal(UiCopy.SubtitleKinds, session.Shell.Status.Text);
        Assert.Null(session.AddSubtitleFile(Path.Combine(workspace.Root, "없는 자막.srt")));
        Assert.Equal(UiCopy.SubtitleFileMissing, session.Shell.Status.Text);
        Assert.Null(session.AddSubtitleFile(@"\\server\share\자막.srt"));
        Assert.Empty(session.Shell.Subtitles.AvailablePaths);

        Assert.True(session.OpenUrl("https://youtu.be/AAAAAAAAAAA").Success);
        Assert.False(session.CanShowSubtitles);
        Assert.Null(session.AddSubtitleFile(file));
        Assert.Equal(UiCopy.CaptionsNotOnYouTube, session.Shell.Status.Text);
    }

    [Fact]
    public void A_drop_is_sorted_into_what_opens_and_the_subtitles_that_go_with_it()
    {
        using var workspace = new TempWorkspace();
        var folder = Directory.CreateDirectory(Path.Combine(workspace.Root, "자막 모음.srt")).FullName;

        var one = FilesToOpen.From(["영화.mkv", "자막.srt", "sub.SMI", "포스터.jpg"]);
        Assert.Equal(["영화.mkv", "포스터.jpg"], one.Media);
        Assert.Equal(["자막.srt", "sub.SMI"], one.Subtitles);

        Assert.Equal(["자막.srt"], FilesToOpen.From(["자막.srt"]).Subtitles);
        Assert.Empty(FilesToOpen.From(["자막.srt"]).Media);

        // A folder may be called anything.
        Assert.Equal([folder], FilesToOpen.From([folder]).Media);

        // Episodes find the files of their own name by themselves; a file of another name has no episode it belongs to.
        var several = FilesToOpen.From(["1화.mkv", "2화.mkv", "자막.srt"]);
        Assert.Equal(["1화.mkv", "2화.mkv"], several.Media);
        Assert.Empty(several.Subtitles);
    }

    [Fact]
    public void The_file_dialogs_speak_korean_and_the_open_dialog_takes_subtitles()
    {
        Assert.Equal("영상과 자막|*.mp4;*.mkv;*.avi;*.wmv;*.mov;*.webm;*.srt;*.smi;*.sami|모든 파일|*.*", SupportedFormats.OpenFileFilter);
        Assert.Equal("영상 파일|*.mp4;*.mkv;*.avi;*.wmv;*.mov;*.webm|모든 파일|*.*", SupportedFormats.VideoFileFilter);
        Assert.Equal("자막 파일|*.srt;*.smi;*.sami", SupportedFormats.SubtitleFileFilter);
        Assert.All(SupportedFormats.Containers, kind => Assert.Contains("*" + kind, SupportedFormats.OpenFileFilter, StringComparison.Ordinal));
        Assert.All(SupportedFormats.SubtitleExtensions, kind => Assert.Contains("*" + kind, SupportedFormats.SubtitleFileFilter, StringComparison.Ordinal));
    }

    [Fact]
    public void The_window_opens_subtitles_from_a_drop_the_sheet_and_the_quick_menu()
    {
        var main = Source("MainWindow.xaml.cs");
        Assert.Contains("OpenPaths(files);", main, StringComparison.Ordinal);
        Assert.Contains("OpenPaths(dialog.FileNames);", main, StringComparison.Ordinal);
        Assert.Contains("FilesToOpen.From(paths)", Source("MainWindow.SeriesPage.cs"), StringComparison.Ordinal);
        Assert.Contains("QuickChoice(UiCopy.OpenSubtitleFile,", Source("MainWindow.QuickMenu.cs"), StringComparison.Ordinal);

        XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";
        var sheet = XDocument.Load(FilePath("MainWindow.xaml")).Descendants().Single(element => (string?)element.Attribute(x + "Name") == "SubtitleSheet");
        var button = sheet.Descendants().Single(element => (string?)element.Attribute(x + "Name") == "OpenSubtitleFileButton");
        Assert.Equal(UiCopy.OpenSubtitleFile, (string?)button.Attribute("Content"));
        // The tick is the mark of the chosen row. An outline would look like the keyboard focus.
        Assert.DoesNotContain("BorderThickness", Source("MainWindow.Subtitles.cs"), StringComparison.Ordinal);
    }

    [Fact]
    public void What_was_saved_in_notepad_is_read_again()
    {
        var edit = Source("MainWindow.QuickMenu.cs");
        Assert.True(edit.IndexOf("_editedSubtitle = (path, File.GetLastWriteTimeUtc(path));", StringComparison.Ordinal) < edit.IndexOf("Process.Start(start);", StringComparison.Ordinal));
        Assert.Contains("Activated += (_, _) => { ReadEditedSubtitleAgain();", Source("MainWindow.FloatingChrome.cs"), StringComparison.Ordinal);
    }

    private static string FilePath(string name) => Path.Combine(RepoSources.AppDirectory(), name);

    private static string Source(string name) => File.ReadAllText(FilePath(name));
}
