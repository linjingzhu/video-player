using System.Text.RegularExpressions;
using VideoPlayer.Core.Playback;

namespace VideoPlayer.Tests;

public class YouTubeListSheetTests
{
    private const string A = "AAAAAAAAAAA";
    private const string B = "BBBBBBBBBBB";

    [Fact]
    public void Remove_and_clear_change_the_list_and_survive_a_restart()
    {
        using var workspace = new TempWorkspace();
        var session = new PlaybackSession(new FakeMediaEngine(), workspace.Data, ytdlpResolver: () => "yt-dlp.exe");
        session.AddYouTubeLinks($"https://youtu.be/{A} https://youtu.be/{B}", "yt-dlp.exe");

        Assert.True(session.RemoveYouTubeListItem(A));
        Assert.False(session.RemoveYouTubeListItem(A));
        var reopened = new PlaybackSession(new FakeMediaEngine(), workspace.Data, ytdlpResolver: () => "yt-dlp.exe");
        Assert.Equal([B], reopened.YouTubeList.Items.Select(item => item.Id));

        reopened.ClearYouTubeList();
        var again = new PlaybackSession(new FakeMediaEngine(), workspace.Data, ytdlpResolver: () => "yt-dlp.exe");
        Assert.Empty(again.YouTubeList.Items);
    }

    [Fact]
    public void Sheet_uses_its_own_theme_with_the_bundled_rounded_icons_and_no_lime_or_app_brushes()
    {
        var theme = RepoSources.Read(Path.Combine("src", "VideoPlayer.App", "Sheets", "YouTubeSheetTheme.xaml"));
        var sheet = RepoSources.Read(Path.Combine("src", "VideoPlayer.App", "Sheets", "YouTubeListSheet.xaml"));
        var app = RepoSources.Read(Path.Combine("src", "VideoPlayer.App", "App.xaml"));

        // The sheet has no palette of its own: it takes the app tokens, so it can never drift from the player.
        Assert.Contains("SkinAAccentBrush", theme, StringComparison.Ordinal);
        Assert.Contains("SkinAPanelBrush", theme, StringComparison.Ordinal);
        Assert.DoesNotMatch(new Regex("=\"#[0-9A-Fa-f]{6,8}\""), theme);
        Assert.Contains("YouTubeSheetTheme.xaml", sheet, StringComparison.Ordinal);
        Assert.DoesNotContain("YtAccentBrush", app, StringComparison.Ordinal);
        foreach (var text in new[] { theme, sheet })
        {
            Assert.DoesNotContain("C6FF00", text, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("4DBA6C", text, StringComparison.OrdinalIgnoreCase);
        }

        Assert.DoesNotMatch(new Regex("<Path\\b[^>]*\\sData=\"(?!\\{)"), sheet);
        Assert.DoesNotMatch(new Regex("=\"#[0-9A-Fa-f]{6,8}\""), sheet);
    }

    [Fact]
    public void Every_static_resource_the_sheet_uses_is_defined_in_its_theme_or_is_a_bundled_icon()
    {
        var theme = RepoSources.Read(Path.Combine("src", "VideoPlayer.App", "Sheets", "YouTubeSheetTheme.xaml"));
        var sheet = RepoSources.Read(Path.Combine("src", "VideoPlayer.App", "Sheets", "YouTubeListSheet.xaml"));
        var icons = RepoSources.Read(Path.Combine("src", "VideoPlayer.App", "Assets", "MaterialIcons.xaml"));
        var defined = Regex.Matches(theme, "x:Key=\"([^\"]+)\"").Select(match => match.Groups[1].Value).ToHashSet();
        var bundledIcons = Regex.Matches(icons, "x:Key=\"(Material\\.[^\"]+)\"").Select(match => match.Groups[1].Value).ToHashSet();
        var used = Regex.Matches(sheet, "\\{StaticResource ([^}]+)\\}").Select(match => match.Groups[1].Value).Distinct().ToList();

        Assert.NotEmpty(used);
        // Colours and styles stay the sheet's own; only the font and the icon geometry are the ones of the whole app.
        Assert.Contains("x:Key=\"UiFont\"", RepoSources.Read(Path.Combine("src", "VideoPlayer.App", "App.xaml")), StringComparison.Ordinal);
        Assert.All(used, key => Assert.True(defined.Contains(key) || bundledIcons.Contains(key) || key == "UiFont", $"{key} is not defined"));
        Assert.Contains(used, key => key.StartsWith("Material.", StringComparison.Ordinal));
    }

    [Fact]
    public void A_title_lookup_replaces_only_an_id_title_and_is_saved()
    {
        using var workspace = new TempWorkspace();
        var session = new PlaybackSession(new FakeMediaEngine(), workspace.Data, ytdlpResolver: () => "yt-dlp.exe");
        session.AddYouTubeLinks($"https://youtu.be/{A}", "yt-dlp.exe");

        Assert.True(session.ApplyYouTubeTitle(A, "진짜 제목"));
        Assert.False(session.ApplyYouTubeTitle(A, "다른 제목"));
        var reopened = new PlaybackSession(new FakeMediaEngine(), workspace.Data, ytdlpResolver: () => "yt-dlp.exe");
        Assert.Equal("진짜 제목", Assert.Single(reopened.YouTubeList.Items).Title);
    }

    [Theory]
    [InlineData(0, "  첫 제목 \n나머지\n", "첫 제목")]
    [InlineData(0, "", null)]
    [InlineData(0, A, null)]
    [InlineData(1, "첫 제목", null)]
    public void ResolveTitle_reads_the_first_line_and_gives_up_on_failure(int exitCode, string output, string? expected)
    {
        var process = new FixedProcess(exitCode, output);

        Assert.Equal(expected, YouTubeListSave.ResolveTitle(A, "yt-dlp.exe", process));
        Assert.DoesNotContain(process.Arguments.Single(), argument => argument.Contains("cookie", StringComparison.OrdinalIgnoreCase));
        Assert.Null(YouTubeListSave.ResolveTitle(A, null, process));
    }

    [Fact]
    public void Prefetch_asks_for_each_playlist_once_and_leaves_the_list_alone_until_the_replay()
    {
        using var workspace = new TempWorkspace();
        var session = new PlaybackSession(new FakeMediaEngine(), workspace.Data, ytdlpResolver: () => "yt-dlp.exe");
        var text = $"https://www.youtube.com/playlist?list=PLabcdefghijkl https://youtu.be/{B}";
        var inner = new FixedProcess(0, $"목록\t{A}\t첫 영상\n");
        var recorder = new RecordingYouTubeProcess(inner);

        YouTubeListSave.AddLinks(new YouTubeListStore(), text, "yt-dlp.exe", recorder);
        Assert.Empty(session.YouTubeList.Items);

        var result = session.AddYouTubeLinks(text, "yt-dlp.exe", recorder);

        Assert.Equal(2, result.Added);
        Assert.Single(inner.Arguments);
        Assert.Equal([A, B], session.YouTubeList.Items.Select(item => item.Id));
    }

    [Fact]
    public void A_process_that_throws_is_replayed_as_a_failed_run_without_running_again()
    {
        var recorder = new RecordingYouTubeProcess(new ThrowingProcess());

        Assert.Equal(-1, recorder.Run("yt-dlp.exe", ["a"]).ExitCode);
        Assert.Equal(-1, recorder.Run("yt-dlp.exe", ["a"]).ExitCode);
        Assert.Equal(1, recorder.RunCount);
    }

    private sealed class FixedProcess(int exitCode, string output) : IYouTubeTextProcess
    {
        public List<IReadOnlyList<string>> Arguments { get; } = [];

        public (int ExitCode, string Output) Run(string executable, IReadOnlyList<string> arguments)
        {
            Arguments.Add(arguments);
            return (exitCode, output);
        }
    }

    private sealed class ThrowingProcess : IYouTubeTextProcess
    {
        public (int ExitCode, string Output) Run(string executable, IReadOnlyList<string> arguments)
            => throw new InvalidOperationException("no yt-dlp");
    }

    [Fact]
    public void Opening_the_list_at_start_is_off_by_default_and_survives_a_restart()
    {
        Assert.False(VideoPlayer.Core.Library.AppSettings.FromJson(null).OpenYouTubeListAtStart);
        Assert.False(VideoPlayer.Core.Library.AppSettings.FromJson("""{"openYouTubeListAtStart":"yes"}""").OpenYouTubeListAtStart);

        using var workspace = new TempWorkspace();
        var session = new PlaybackSession(new FakeMediaEngine(), workspace.Data, ytdlpResolver: () => "yt-dlp.exe");
        Assert.False(session.OpenYouTubeListAtStart);

        session.OpenYouTubeListAtStart = true;
        var reopened = new PlaybackSession(new FakeMediaEngine(), workspace.Data, ytdlpResolver: () => "yt-dlp.exe");
        Assert.True(reopened.OpenYouTubeListAtStart);

        reopened.OpenYouTubeListAtStart = false;
        Assert.False(new PlaybackSession(new FakeMediaEngine(), workspace.Data, ytdlpResolver: () => "yt-dlp.exe").OpenYouTubeListAtStart);
    }

    [Fact]
    public void The_start_setting_is_a_menu_item_and_is_applied_only_when_no_files_were_passed()
    {
        var menu = RepoSources.Read(Path.Combine("src", "VideoPlayer.App", "YouTubeListMenu.cs"));
        var app = RepoSources.Read(Path.Combine("src", "VideoPlayer.App", "App.xaml.cs"));
        var window = RepoSources.MainWindowCode();

        Assert.Contains("OpenAtStartLabel", menu, StringComparison.Ordinal);
        Assert.Contains("IsCheckable = true", menu, StringComparison.Ordinal);
        Assert.Contains("OpenYouTubeListAtStartIfWanted(args.Length > 0)", app, StringComparison.Ordinal);
        Assert.Contains("launchedWithFiles", window, StringComparison.Ordinal);
        Assert.Contains("IESEO_SKIP_STARTUP_SHEET", window, StringComparison.Ordinal);
        Assert.Contains("IESEO_SKIP_STARTUP_SHEET", RepoSources.Read(Path.Combine("tests", "VideoPlayer.Smoke", "Program.cs")), StringComparison.Ordinal);
    }

    /// <summary>With the list of a whole series nobody could see where it had got to; the playlist beside the picture always said it.</summary>
    [Fact]
    public void The_row_of_the_open_video_says_so_and_follows_the_player()
    {
        var code = RepoSources.Read(Path.Combine("src", "VideoPlayer.App", "Sheets", "YouTubeListSheet.xaml.cs"));
        var sheet = RepoSources.Read(Path.Combine("src", "VideoPlayer.App", "Sheets", "YouTubeListSheet.xaml"));

        Assert.Contains("playing ? UiCopy.NowPlaying : \"\"", code, StringComparison.Ordinal);
        Assert.Contains("ToString() => State.Length > 0 ? $\"{State} · {Title}\" : Title;", code, StringComparison.Ordinal);
        Assert.Contains("Text=\"{Binding State}\"", sheet, StringComparison.Ordinal);
        // The window is open while the player goes on to the next video of the list.
        Assert.Contains("_youTubeListSheet?.FollowPlayer();", RepoSources.MainWindowCode(), StringComparison.Ordinal);
    }

    /// <summary>저장 is a file on the disk everywhere else in the player, and nothing of these videos is on the disk.</summary>
    [Fact]
    public void A_video_stands_in_the_list_and_is_not_called_saved()
    {
        Assert.Equal("목록에 있는 영상 3개", YouTubeListSave.CountLabel(3));
        Assert.Equal("목록에 영상이 없습니다.", YouTubeListSave.EmptyLabel);
        foreach (var file in new[] { "MainWindow.xaml", "YouTubeListMenu.cs", Path.Combine("Sheets", "YouTubeListSheet.xaml"), Path.Combine("Sheets", "YouTubeListSheet.xaml.cs") })
        {
            var text = RepoSources.Read(Path.Combine("src", "VideoPlayer.App", file));
            Assert.DoesNotContain("저장된 유튜브", text, StringComparison.Ordinal);
            Assert.DoesNotContain("저장된 영상", text, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void The_sheet_offers_only_what_can_work_and_names_its_rows_for_assistive_technology()
    {
        var sheet = RepoSources.Read(Path.Combine("src", "VideoPlayer.App", "Sheets", "YouTubeListSheet.xaml"));
        var code = RepoSources.Read(Path.Combine("src", "VideoPlayer.App", "Sheets", "YouTubeListSheet.xaml.cs"));

        Assert.Contains("ExportButton.IsEnabled = items.Count > 0 && !_busy;", code, StringComparison.Ordinal);
        Assert.Contains("AutomationProperties.Name=\"목록에 있는 영상\"", sheet, StringComparison.Ordinal);
        Assert.Contains("AutomationProperties.Name=\"{Binding Title, StringFormat=재생 · {0}}\"", sheet, StringComparison.Ordinal);

        // Tab order follows reading order: link box, add, the list, then the footer (empty list, save, close), the title X last.
        var order = new[] { "TabIndex=\"1\" Background", "TabIndex=\"2\">", "TabIndex=\"3\" Background", "TabIndex=\"4\">", "TabIndex=\"5\">" };
        var last = -1;
        foreach (var marker in order)
        {
            var at = sheet.IndexOf(marker, StringComparison.Ordinal);
            Assert.True(at >= 0, marker);
            Assert.True(at != last, marker);
            last = at;
        }

        Assert.True(
            sheet.IndexOf("KeyboardNavigation.TabIndex=\"0\" AutomationProperties.Name=\"목록 비우기\"", StringComparison.Ordinal) >= 0
            && sheet.IndexOf("KeyboardNavigation.TabIndex=\"1\" ToolTip=\"자막이 있는 영상을 텍스트 파일로 저장\"", StringComparison.Ordinal) >= 0
            && sheet.IndexOf("MinWidth=\"72\" KeyboardNavigation.TabIndex=\"3\"", StringComparison.Ordinal) >= 0);
    }
}
