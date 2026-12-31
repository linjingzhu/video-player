using System.Text.RegularExpressions;
using VideoPlayer.Core.Library;
using VideoPlayer.Core.Shell;
using VideoPlayer.Core.Summary;

namespace VideoPlayer.Tests;

// Answers: is 요약 HTML 만들기 wired into the menu, Esc, the banner and the settings, and does the feature stay on this
// computer? These read source text and JSON; they do not run the window.
public class SummaryWiringTests
{
    private static string Read(params string[] path) => RepoSources.Read(Path.Combine(path));

    [Fact]
    public void The_view_menu_has_one_summary_row_after_capture_and_before_the_range_separator()
    {
        var xaml = Read("src", "VideoPlayer.App", "MainWindow.xaml");
        var capture = xaml.IndexOf("Tag=\"capture\"", StringComparison.Ordinal);
        var summary = xaml.IndexOf("Tag=\"summary\" Header=\"요약 HTML 만들기\" Click=\"SummaryMenu_Click\"", StringComparison.Ordinal);
        var separator = xaml.IndexOf("Tag=\"sep:range\"", StringComparison.Ordinal);
        Assert.True(capture > 0 && summary > capture && separator > summary);
        Assert.Single(Regex.Matches(xaml, "Tag=\"summary\""));
        Assert.Equal(SummaryCopy.MenuHeader, "요약 HTML 만들기");

        Assert.True(MenuOrder.Rank("summary", 0) > MenuOrder.Rank("capture", 0));
        Assert.True(MenuOrder.Rank("summary", 0) < MenuOrder.Rank("sep:range", 0));
    }

    [Fact]
    public void A_greyed_out_summary_row_says_what_turns_it_on()
    {
        var reasons = Read("src", "VideoPlayer.App", "MenuReasons.cs");
        Assert.Contains("(\"summary\", \"\")", reasons, StringComparison.Ordinal);
        Assert.Contains("\"summary\" => none ? OpenVideoFirst : \"파일·유튜브 영상에서만\"", reasons, StringComparison.Ordinal);
        Assert.Contains("SetMenuEnabled(menu, \"summary\", SummarySupported);", RepoSources.MainWindowCode(), StringComparison.Ordinal);
    }

    [Fact]
    public void Esc_cancels_a_running_summary_the_banner_stays_while_it_runs_and_closing_the_window_cancels_it()
    {
        var code = RepoSources.MainWindowCode();
        // Many minutes of work must not go with the key that closes a sheet, the playlist or fullscreen: those come first, everywhere.
        Assert.Contains("private bool EscClosesSomething => AnySheetOpen() || PlaylistHasKeyboard || _fullscreen || SeriesPage.IsVisible;", code, StringComparison.Ordinal);
        Assert.DoesNotContain("case Key.Escape when SummaryRunning", code, StringComparison.Ordinal);
        // Only a notice runs out; the line of the job that is running does not.
        Assert.Contains("&& clip.Text != RunningJobText", code, StringComparison.Ordinal);
        Assert.Contains("=> DownloadRunning || SummaryRunning ? _jobText", code, StringComparison.Ordinal);

        // The floating controller's "first Esc only hands focus back" rule must not swallow the cancel.
        var early = code.IndexOf("if (e.Key == Key.Escape && (SummaryRunning || DownloadRunning) && !EscClosesSomething)", StringComparison.Ordinal);
        var capture = code.IndexOf("if (e.Key == Key.Escape && _session.IsCapturing)", StringComparison.Ordinal);
        Assert.True(capture > 0 && capture < early, "Esc stops a running capture first, and only that");
        var handsFocusBack = code.IndexOf("e.Key == Key.Escape && FloatingChromeHasKeyboardFocus()", StringComparison.Ordinal);
        Assert.True(early > 0 && early < handsFocusBack, "Esc cancels the summary before the floating chrome takes it");

        var closing = code[code.IndexOf("private void OnClosing", StringComparison.Ordinal)..];
        Assert.Contains("CancelSummary();", closing[..Math.Min(400, closing.Length)], StringComparison.Ordinal);
    }

    [Fact]
    public void Closing_ends_a_clip_a_download_and_a_summary_and_waits_for_their_unfinished_files_to_go()
    {
        var code = RepoSources.MainWindowCode();
        var closing = code[code.IndexOf("private void OnClosing", StringComparison.Ordinal)..];
        var stop = closing.IndexOf("_clipRunner.Stop();", StringComparison.Ordinal);
        var wait = closing.IndexOf("Task.WhenAll(ending)", StringComparison.Ordinal);
        Assert.True(stop > 0 && stop < wait && wait < closing.IndexOf("_engine.Dispose();", StringComparison.Ordinal));
        Assert.Contains("_clipRun = run;", code, StringComparison.Ordinal);
        Assert.Contains("_downloadRun = run;", code, StringComparison.Ordinal);
        Assert.Contains("_summaryRun = run;", code, StringComparison.Ordinal);

        var runner = Read("src", "VideoPlayer.App", "Clip", "FfmpegClipRunner.cs");
        Assert.Contains("_stop.Token.Register(() => Kill(process))", runner, StringComparison.Ordinal);
    }

    [Fact]
    public void The_summary_runs_off_the_ui_thread_asks_before_the_download_and_saves_in_the_capture_folder()
    {
        var code = Read("src", "VideoPlayer.App", "MainWindow.Summary.cs");
        Assert.Contains("var run = Task.Run(() => new VideoSummaryJob(environment)", code, StringComparison.Ordinal);
        Assert.Matches(new Regex(@"ConfirmDialog\.Ask\(\s*this,\s*SummaryCopy\.ModelDownloadQuestion\([^)]*\),\s*SummaryCopy\.ModelDownloadYes,\s*careful: true\)"), code);
        Assert.Contains("StillFrameCapture.ResolveFolder(_session.Settings.CaptureFolder)", code, StringComparison.Ordinal);
        Assert.Contains("WhisperModel.ModelPath(_session.DataDirectory)", code, StringComparison.Ordinal);
        Assert.Contains("ShowSummaryBanner(ClipBannerKind.Info, text, Path.GetDirectoryName(result.Path));", code, StringComparison.Ordinal);
    }

    [Fact]
    public void A_local_video_is_titled_by_its_file_name_not_by_the_app_name()
    {
        var code = Read("src", "VideoPlayer.App", "MainWindow.Summary.cs");
        Assert.Contains("Path.GetFileNameWithoutExtension(current.Path)", code, StringComparison.Ordinal);
    }

    [Fact]
    public void Only_the_pinned_model_download_and_youtube_links_name_a_host_in_the_summary_sources()
    {
        var files = Directory.GetFiles(Path.GetDirectoryName(RepoSources.Find(Path.Combine("src", "VideoPlayer.Core", "Summary", "SummaryCopy.cs")))!, "*.cs")
            .Append(RepoSources.Find(Path.Combine("src", "VideoPlayer.App", "MainWindow.Summary.cs")));
        var hosts = files
            .SelectMany(file => Regex.Matches(File.ReadAllText(file), "https?://([A-Za-z0-9.\\[\\]:-]+)").Select(match => match.Groups[1].Value))
            .Select(host => host.Split(':')[0].TrimEnd('/'))
            .Distinct()
            .OrderBy(host => host, StringComparer.Ordinal)
            .ToList();

        // No analytics, no remote model service and no other download host.
        Assert.Equal(["127.0.0.1", "huggingface.co", "www.youtube.com"], hosts.Where(host => host.Length > 0 && !host.StartsWith('[')));
    }

    [Fact]
    public void The_summary_never_sets_cookie_login_or_header_options_on_the_tools()
    {
        var sources = Directory.GetFiles(Path.GetDirectoryName(RepoSources.Find(Path.Combine("src", "VideoPlayer.Core", "Summary", "SummaryCopy.cs")))!, "*.cs")
            .Select(File.ReadAllText);
        foreach (var text in sources)
        {
            Assert.DoesNotContain("--cookies", text, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("--username", text, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("--add-header", text, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("DefaultRequestHeaders", text, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void The_model_and_address_settings_default_to_nothing_and_round_trip()
    {
        Assert.DoesNotContain("summaryModel", new AppSettings().ToJson(), StringComparison.Ordinal);
        Assert.DoesNotContain("ollamaUrl", new AppSettings().ToJson(), StringComparison.Ordinal);

        var loaded = AppSettings.FromJson("""{"summaryModel":" gemma3:12b ","ollamaUrl":"http://localhost:11434"}""");
        Assert.Equal("gemma3:12b", loaded.SummaryModel);
        Assert.Equal("http://localhost:11434", loaded.OllamaUrl);
        Assert.Null(AppSettings.FromJson("""{"summaryModel":7}""").SummaryModel);
    }

    [Fact]
    public void The_release_package_carries_whisper_beside_the_app_with_pinned_hashes()
    {
        var script = Read("scripts", "package-release.ps1");
        Assert.Contains("whisper-bin-x64.zip", script, StringComparison.Ordinal);
        Assert.Contains("ecca07b277d943e9b9f4712856a144b857271a6b333104e511e1988e80db582b", script, StringComparison.Ordinal);
        Assert.Contains("whisper-cli.exe", script, StringComparison.Ordinal);
        Assert.Contains("\"whisper\"", script, StringComparison.Ordinal);
    }
}
