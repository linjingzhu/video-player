using System.Diagnostics;
using System.Text.Json;
using VideoPlayer.Core.Playback;
using VideoPlayer.Core.Transcripts;

namespace VideoPlayer.Tests;

public class SubtitleExportTests
{
    private const string Id = "AAAAAAAAAAA";

    private const string ManualVtt = """
        WEBVTT

        00:00:01.000 --> 00:00:03.000
        안녕하세요 &amp; 환영합니다

        00:00:03.000 --> 00:00:05.000
        <c>안녕하세요 &amp; 환영합니다</c>
        """;

    private const string RollingAutoVtt = """
        WEBVTT

        00:00:00.000 --> 00:00:02.000
        hello everyone welcome

        00:00:02.000 --> 00:00:04.000
        hello everyone welcome
        to the show

        00:00:04.000 --> 00:00:06.000
        to the show today
        """;

    private static JsonElement Info(string json) => JsonDocument.Parse(json).RootElement;

    // ----- SubtitleText -----

    [Fact]
    public void Manual_captions_keep_repeated_lines_and_decode_markup()
    {
        var lines = SubtitleText.ToLines(ManualVtt, "vtt", dedupe: false);

        Assert.Equal(["안녕하세요 & 환영합니다", "안녕하세요 & 환영합니다"], lines.Select(line => line.Text));
        Assert.Equal([1.0, 3.0], lines.Select(line => line.Start));
    }

    [Fact]
    public void Automatic_captions_keep_only_the_new_words_of_each_rolling_cue()
    {
        var lines = SubtitleText.ToLines(RollingAutoVtt, "vtt", dedupe: true);

        Assert.Equal(["hello everyone welcome", "to the show", "today"], lines.Select(line => line.Text));
    }

    [Fact]
    public void Json3_events_become_lines_and_empty_events_are_skipped()
    {
        var raw = """{"events":[{"tStartMs":1500,"segs":[{"utf8":"가나"},{"utf8":"다"}]},{"tStartMs":2000,"segs":[{"utf8":"\n"}]},{"tStartMs":4000,"segs":[{"utf8":"라마"}]}]}""";

        var lines = SubtitleText.ToLines(raw, "json3", dedupe: false);

        Assert.Equal(["가나다", "라마"], lines.Select(line => line.Text));
        Assert.Equal([1.5, 4.0], lines.Select(line => line.Start));
    }

    [Theory]
    [InlineData("00:01:02.500", 62.5)]
    [InlineData("1:02,5", 62.5)]
    [InlineData("01:00:00.000", 3600.0)]
    public void Timestamps_are_read_in_long_and_short_form(string token, double seconds)
        => Assert.Equal(seconds, SubtitleText.ParseTimestamp(token));

    [Theory]
    [InlineData("<html><body>blocked</body></html>", false)]
    [InlineData("WEBVTT\n\n", true)]
    public void An_html_error_page_is_not_a_subtitle(string raw, bool expected)
        => Assert.Equal(expected, SubtitleText.LooksLikeSubtitle(raw));

    [Fact]
    public void Malformed_json3_gives_no_lines()
        => Assert.Empty(SubtitleText.ToLines("{\"events\": [", "json3", dedupe: false));

    // ----- SubtitleTracks -----

    [Fact]
    public void Original_language_comes_from_the_orig_marker_then_the_language_field()
    {
        Assert.Equal("ko", SubtitleTracks.OriginalLanguage(Info("""{"automatic_captions":{"ko-orig":[{"ext":"vtt"}],"en":[{"ext":"vtt"}]},"language":"en"}""")));
        Assert.Equal("ja", SubtitleTracks.OriginalLanguage(Info("""{"language":"ja+en"}""")));
        Assert.Null(SubtitleTracks.OriginalLanguage(Info("{}")));
    }

    [Fact]
    public void Choices_put_the_manual_track_before_the_automatic_one()
    {
        var info = Info("""{"language":"ko","subtitles":{"ko":[{"ext":"vtt"}]},"automatic_captions":{"ko-orig":[{"ext":"vtt"}]}}""");

        var choices = SubtitleTracks.Choices(info, null);

        Assert.Equal([("manual", "ko"), ("auto", "ko-orig")], choices.Select(choice => (choice.Kind, choice.Lang)));
    }

    [Fact]
    public void Choices_are_empty_without_a_usable_track()
    {
        Assert.Empty(SubtitleTracks.Choices(Info("""{"language":"ko","subtitles":{"ko":[]}}"""), null));
        Assert.Equal("ko", Assert.Single(SubtitleTracks.Choices(Info("""{"subtitles":{"ko":[{"ext":"vtt"}]}}"""), "ko")).Lang);
    }

    [Theory]
    [InlineData("""{"ko":[{"ext":"vtt"}],"en-US":[{"ext":"vtt"}],"en":[{"ext":"vtt"}]}""", "en")]
    [InlineData("""{"ko":[{"ext":"vtt"}],"en-US":[{"ext":"vtt"}]}""", "en-US")]
    [InlineData("""{"ja":[{"ext":"vtt"}],"en-GB":[{"ext":"vtt"}]}""", "en-GB")]
    [InlineData("""{"en":[],"ko":[{"ext":"vtt"}],"en-GB":[{"ext":"vtt"}]}""", "en-GB")]
    [InlineData("""{"live_chat":[{"ext":"json"}],"ko":[{"ext":"vtt"}],"de":[{"ext":"vtt"}]}""", "ko")]
    [InlineData("""{"fr":[],"ja":[{"ext":"vtt"}],"de":[{"ext":"vtt"}]}""", "ja")]
    public void Without_an_original_language_the_english_or_else_first_manual_track_is_used(string subtitles, string expected)
    {
        var info = Info($$$"""{"subtitles":{{{subtitles}}},"automatic_captions":{"en":[{"ext":"vtt"}]}}""");

        var choice = Assert.Single(SubtitleTracks.Choices(info, null));

        Assert.Equal(("manual", expected), (choice.Kind, choice.Lang));
    }

    [Theory]
    [InlineData("""{"automatic_captions":{"en":[{"ext":"vtt"}]}}""")]
    [InlineData("""{"subtitles":{},"automatic_captions":{"en":[{"ext":"vtt"}]}}""")]
    [InlineData("""{"subtitles":{"live_chat":[{"ext":"json"}]}}""")]
    public void Without_an_original_language_automatic_captions_and_live_chat_are_not_used(string json)
        => Assert.Empty(SubtitleTracks.Choices(Info(json), null));

    [Theory]
    [InlineData("""{"language":"ko","subtitles":{"en":[{"ext":"vtt"}]}}""", null)]
    [InlineData("""{"subtitles":{"en":[{"ext":"vtt"}]}}""", "ko")]
    public void A_known_or_requested_language_does_not_fall_back_to_another(string json, string? lang)
        => Assert.Empty(SubtitleTracks.Choices(Info(json), lang));

    [Theory]
    [InlineData("en", new[] { "en-US", "en", "en-orig" }, "en")]
    [InlineData("en", new[] { "en-orig", "en-GB" }, "en-orig")]
    [InlineData("pt-BR", new[] { "pt", "pt-BR" }, "pt-BR")]
    [InlineData("ko", new[] { "ja", "en" }, null)]
    public void A_language_key_is_matched_by_exact_code_then_by_base_language(string code, string[] keys, string? expected)
        => Assert.Equal(expected, SubtitleTracks.MatchLanguageKey(keys, code));

    // ----- TranscriptDocument -----

    [Fact]
    public void File_names_drop_forbidden_characters_and_trailing_dots()
    {
        Assert.Equal("AAAAAAAAAAA_제목 일부.txt", TranscriptDocument.BuildFileName(Id, "제목: <일부>?."));
        Assert.Equal("AAAAAAAAAAA.txt", TranscriptDocument.BuildFileName(Id, "???"));
        Assert.Equal(Id.Length + 1 + 100 + 4, TranscriptDocument.BuildFileName(Id, new string('가', 300)).Length);
    }

    [Fact]
    public void Document_has_a_source_line_a_blank_line_then_the_text()
    {
        var lines = new[] { new SubtitleLine(3725, "하나"), new SubtitleLine(4000, "") };

        Assert.Equal("출처: 수동 자막\n\n하나\n", TranscriptDocument.Render(TranscriptDocument.SourceManual, lines, timestamps: false));
        Assert.Equal("출처: 자동 자막\n\n[01:02:05] 하나\n", TranscriptDocument.Render(TranscriptDocument.SourceAuto, lines, timestamps: true));
        Assert.Equal("출처: 수동 자막\n\n", TranscriptDocument.Render(TranscriptDocument.SourceManual, [], timestamps: false));
    }

    // ----- Exporter with a fake yt-dlp -----

    [Fact]
    public void A_manual_track_is_saved_with_its_source_and_a_safe_file_name()
    {
        using var workspace = new TempWorkspace();
        var runner = new FakeRunner(Json("ko", manual: "ko", auto: "ko-orig", title: "첫: 영상"), ("ko", ManualVtt));

        var result = new SubtitleExporter(runner, "yt-dlp.exe", workspace.Data).Export(Id, Path.Combine(workspace.Data, "out"));

        Assert.True(result.Success, result.Status);
        Assert.Equal("manual", result.Source);
        Assert.Equal(Path.Combine(workspace.Data, "out", "AAAAAAAAAAA_첫 영상.txt"), result.Path);
        Assert.Equal("출처: 수동 자막\n\n안녕하세요 & 환영합니다\n안녕하세요 & 환영합니다\n", File.ReadAllText(result.Path!));
        Assert.DoesNotContain(new byte[] { 0xEF, 0xBB, 0xBF }, new[] { File.ReadAllBytes(result.Path!).Take(3).ToArray() });
        Assert.DoesNotContain(Directory.GetDirectories(workspace.Data), path => Path.GetFileName(path).StartsWith("ieseo-sub-"));
    }

    [Fact]
    public void Without_a_manual_track_the_automatic_one_is_used_and_de_duplicated()
    {
        using var workspace = new TempWorkspace();
        var runner = new FakeRunner(Json("en", manual: null, auto: "en-orig", title: "T"), ("en-orig", RollingAutoVtt));

        var result = new SubtitleExporter(runner, "yt-dlp.exe", workspace.Data).Export(Id, Path.Combine(workspace.Data, "out"));

        Assert.True(result.Success, result.Status);
        Assert.Equal("auto", result.Source);
        Assert.Equal("출처: 자동 자막\n\nhello everyone welcome\nto the show\ntoday\n", File.ReadAllText(result.Path!));
        Assert.Contains("--write-auto-subs", runner.Calls.Last());
        Assert.DoesNotContain("--write-subs", runner.Calls.Last());
    }

    [Fact]
    public void An_empty_manual_file_falls_back_to_the_automatic_track()
    {
        using var workspace = new TempWorkspace();
        var runner = new FakeRunner(Json("en", manual: "en", auto: "en-orig", title: "T"), ("en", "WEBVTT\n\n"), ("en-orig", RollingAutoVtt));

        var result = new SubtitleExporter(runner, "yt-dlp.exe", workspace.Data).Export(Id, Path.Combine(workspace.Data, "out"));

        Assert.True(result.Success, result.Status);
        Assert.Equal("auto", result.Source);
    }

    [Fact]
    public void A_video_without_subtitles_reports_it_and_writes_nothing()
    {
        using var workspace = new TempWorkspace();
        var runner = new FakeRunner("""{"id":"AAAAAAAAAAA","title":"T","language":"ko"}""");

        var result = new SubtitleExporter(runner, "yt-dlp.exe", workspace.Data).Export(Id, Path.Combine(workspace.Data, "out"));

        Assert.False(result.Success);
        Assert.Equal(SubtitleExporter.NoSubtitles, result.Status);
        Assert.False(Directory.Exists(Path.Combine(workspace.Data, "out")));
    }

    [Theory]
    [InlineData("ERROR: [youtube] x: Private video. Sign in", YtDlpErrors.Private)]
    [InlineData("ERROR: This video is available to this channel's members only. Join this channel", YtDlpErrors.MembersOnly)]
    [InlineData("ERROR: Sign in to confirm your age", YtDlpErrors.AgeRestricted)]
    [InlineData("ERROR: The uploader has not made this video available in your country", YtDlpErrors.Region)]
    [InlineData("ERROR: Video not available in your country", YtDlpErrors.Region)]
    [InlineData("ERROR: Video unavailable", YtDlpErrors.Unavailable)]
    [InlineData("something odd", YtDlpErrors.Generic)]
    public void A_failed_info_call_is_reported_with_a_short_korean_reason(string stderr, string expected)
    {
        using var workspace = new TempWorkspace();
        var runner = new FakeRunner(new YtDlpRun(1, "", stderr));

        var result = new SubtitleExporter(runner, "yt-dlp.exe", workspace.Data).Export(Id, Path.Combine(workspace.Data, "out"));

        Assert.False(result.Success);
        Assert.Equal(expected, result.Status);
    }

    [Theory]
    [InlineData("private", YtDlpErrors.Private)]
    [InlineData("subscriber_only", YtDlpErrors.MembersOnly)]
    [InlineData("premium_only", YtDlpErrors.Paid)]
    public void An_availability_that_needs_a_login_is_refused_without_fetching_subtitles(string availability, string expected)
    {
        using var workspace = new TempWorkspace();
        var runner = new FakeRunner(
            """{"id":"AAAAAAAAAAA","availability":"AVAILABILITY","language":"ko","subtitles":{"ko":[{"ext":"vtt"}]}}"""
                .Replace("AVAILABILITY", availability));

        var result = new SubtitleExporter(runner, "yt-dlp.exe", workspace.Data).Export(Id, Path.Combine(workspace.Data, "out"));

        Assert.Equal(expected, result.Status);
        Assert.Single(runner.Calls);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("[1,2]")]
    [InlineData("")]
    public void Malformed_info_output_is_a_failure_not_a_crash(string output)
    {
        using var workspace = new TempWorkspace();
        var runner = new FakeRunner(output);

        var result = new SubtitleExporter(runner, "yt-dlp.exe", workspace.Data).Export(Id, Path.Combine(workspace.Data, "out"));

        Assert.False(result.Success);
        Assert.Equal(YtDlpErrors.Generic, result.Status);
    }

    [Fact]
    public void A_missing_yt_dlp_or_a_bad_id_is_refused_before_any_process_runs()
    {
        var runner = new FakeRunner("{}");

        Assert.False(new SubtitleExporter(runner, null).Export(Id, "x").Success);
        Assert.False(new SubtitleExporter(runner, "yt-dlp.exe").Export("not an id", "x").Success);
        Assert.Empty(runner.Calls);
    }

    [Fact]
    public void A_failed_subtitle_download_is_reported()
    {
        using var workspace = new TempWorkspace();
        var runner = new FakeRunner(Json("ko", manual: "ko", auto: null, title: "T")) { SubtitleExitCode = 1 };

        var result = new SubtitleExporter(runner, "yt-dlp.exe", workspace.Data).Export(Id, Path.Combine(workspace.Data, "out"));

        Assert.Equal(SubtitleExporter.SubtitleFailed, result.Status);
    }

    [Fact]
    public void No_command_carries_cookies_a_login_headers_or_a_range()
    {
        using var workspace = new TempWorkspace();
        var runner = new FakeRunner(Json("ko", manual: "ko", auto: null, title: "T"), ("ko", ManualVtt));

        new SubtitleExporter(runner, "yt-dlp.exe", workspace.Data).Export(Id, Path.Combine(workspace.Data, "out"));

        var forbidden = new[] { "cookie", "username", "password", "netrc", "header", "range", "browser" };
        Assert.All(runner.Calls.SelectMany(call => call), argument =>
            Assert.DoesNotContain(forbidden, word => argument.StartsWith("--" + word, StringComparison.OrdinalIgnoreCase)
                || argument.Contains("-" + word, StringComparison.OrdinalIgnoreCase) && argument.StartsWith("--", StringComparison.Ordinal)
                || argument is "-u" or "-p" or "-n"));
        Assert.All(runner.Calls, call => Assert.Contains("--no-playlist", call));
    }

    [Fact]
    public async Task A_batch_runs_at_most_three_videos_at_once_and_reports_each()
    {
        using var workspace = new TempWorkspace();
        var runner = new FakeRunner(Json("ko", manual: "ko", auto: null, title: "T"), ("ko", ManualVtt)) { Delay = TimeSpan.FromMilliseconds(40) };
        var ids = Enumerable.Range(0, 9).Select(index => $"{(char)('A' + index)}AAAAAAAAAA").ToList();
        var steps = new List<int>();

        var results = await SubtitleBatch.RunAsync(
            ids,
            new SubtitleExporter(runner, "yt-dlp.exe", workspace.Data),
            Path.Combine(workspace.Data, "out"),
            (done, _) => { lock (steps) { steps.Add(done); } });

        Assert.Equal(9, results.Count);
        Assert.All(results, item => Assert.True(item.Result.Success, item.Result.Status));
        Assert.InRange(runner.MaxConcurrent, 1, SubtitleBatch.MaxAtOnce);
        Assert.Equal(Enumerable.Range(1, 9), steps.Order());
    }

    [Fact]
    public void Every_command_ignores_the_users_yt_dlp_config_so_no_saved_cookie_or_login_applies()
    {
        using var workspace = new TempWorkspace();
        var runner = new FakeRunner(Json("ko", manual: "ko", auto: null, title: "T"), ("ko", ManualVtt));

        new SubtitleExporter(runner, "yt-dlp.exe", workspace.Data).Export(Id, Path.Combine(workspace.Data, "out"));
        Assert.Equal(2, runner.Calls.Count);
        Assert.All(runner.Calls, call => Assert.Contains("--ignore-config", call));
        Assert.Contains("--ignore-config", YouTubeListSave.TitleArguments(Id));
    }

    [Fact]
    public void Every_yt_dlp_command_whose_text_is_read_back_asks_for_utf8()
    {
        // yt-dlp.exe writes in the console code page when its output is redirected (Korean Windows: cp949) and ignores
        // PYTHONUTF8 here, so Korean titles arrived as replacement characters. Only --encoding fixes it.
        foreach (var arguments in new[]
                 {
                     SubtitleExporter.InfoArguments(Id),
                     YouTubeListSave.TitleArguments(Id),
                     YouTubeListSave.PlaylistArguments("https://www.youtube.com/playlist?list=PL1234567890")
                 })
        {
            var at = arguments.ToList().IndexOf("--encoding");
            Assert.True(at >= 0 && arguments[at + 1] == "utf-8", string.Join(' ', arguments));
        }
    }

    [Fact]
    public void The_temp_folder_is_passed_with_dash_P_so_a_percent_sign_in_the_path_is_not_a_template()
    {
        var arguments = SubtitleExporter.SubtitleArguments(Id, new SubtitleChoice("manual", "ko"), @"C:\Users\50%\Temp\x");

        Assert.Equal(@"C:\Users\50%\Temp\x", arguments[arguments.ToList().IndexOf("-P") + 1]);
        Assert.Equal("%(id)s.%(ext)s", arguments[arguments.ToList().IndexOf("-o") + 1]);
    }

    [Fact]
    public void An_absurd_timestamp_is_read_without_throwing()
    {
        var vtt = "WEBVTT\n\n99999999999:00:00.000 --> 99999999999:00:05.000\n안녕\n";

        Assert.Equal("안녕", Assert.Single(SubtitleText.ToLines(vtt, "vtt", dedupe: false)).Text);
    }

    [Fact]
    public void A_long_title_is_never_cut_through_a_surrogate_pair()
    {
        var name = TranscriptDocument.SanitizeTitle(new string('a', 99) + "😀😀");

        Assert.DoesNotContain(name, character => char.IsSurrogate(character) && !char.IsSurrogatePair(name, name.IndexOf(character)));
        Assert.Equal(new string('a', 99), name);
    }

    [Fact]
    public void A_timed_out_run_is_reported_as_slow_not_as_a_bad_video()
    {
        using var workspace = new TempWorkspace();
        var runner = new FakeRunner(new YtDlpRun(-1, "", YtDlpProcessRunner.TimeoutMarker));

        var result = new SubtitleExporter(runner, "yt-dlp.exe", workspace.Data).Export(Id, Path.Combine(workspace.Data, "out"));

        Assert.Equal(YtDlpErrors.TimedOut, result.Status);
    }

    [Fact]
    public async Task A_video_that_blows_up_is_one_failure_and_the_rest_of_the_batch_still_reports()
    {
        using var workspace = new TempWorkspace();
        var runner = new ExplodingRunner("BBBBBBBBBBB", new FakeRunner(Json("ko", manual: "ko", auto: null, title: "T"), ("ko", ManualVtt)));

        var results = await SubtitleBatch.RunAsync(
            [Id, "BBBBBBBBBBB"],
            new SubtitleExporter(runner, "yt-dlp.exe", workspace.Data),
            Path.Combine(workspace.Data, "out"));

        Assert.True(results.Single(item => item.Id == Id).Result.Success);
        Assert.Equal(SubtitleExporter.SubtitleFailed, results.Single(item => item.Id == "BBBBBBBBBBB").Result.Status);
    }

    [Fact]
    public async Task Cancelling_ends_the_running_programs_and_leaves_neither_a_text_nor_a_temporary_folder()
    {
        using var workspace = new TempWorkspace();
        using var cancel = new CancellationTokenSource();
        var output = Path.Combine(workspace.Data, "out");
        var batch = SubtitleBatch.RunAsync(
            Enumerable.Range(0, 5).Select(index => $"{(char)('A' + index)}AAAAAAAAAA").ToList(),
            new SubtitleExporter(new HangingRunner(Json("ko", manual: "ko", auto: null, title: "T")), "yt-dlp.exe", workspace.Data),
            output,
            cancel: cancel.Token);
        var clock = Stopwatch.StartNew();
        while (Directory.GetFiles(workspace.Data, "*.part", SearchOption.AllDirectories).Length < SubtitleBatch.MaxAtOnce)
        {
            Assert.True(clock.Elapsed < TimeSpan.FromSeconds(60), "three programs with an open file were expected");
            await Task.Delay(50);
        }

        // The file is there a moment before the program that fills it.
        await Task.Delay(300);
        clock.Restart();
        cancel.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => batch);

        // Left alone they go on for a minute. Windows keeps the folder as long as one of them has its file open.
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(20), $"it took {clock.Elapsed}");
        Assert.Empty(Directory.GetDirectories(workspace.Data, "ieseo-sub-*"));
        Assert.False(Directory.Exists(output));
    }

    [Fact]
    public void Subtitles_that_arrive_while_the_export_is_cancelled_are_not_written()
    {
        using var workspace = new TempWorkspace();
        using var cancel = new CancellationTokenSource();
        var runner = new FakeRunner(Json("ko", manual: "ko", auto: null, title: "T"), ("ko", ManualVtt)) { SubtitlesArrived = cancel.Cancel };
        var output = Path.Combine(workspace.Data, "out");

        Assert.ThrowsAny<OperationCanceledException>(
            () => new SubtitleExporter(runner, "yt-dlp.exe", workspace.Data).Export(Id, output, cancel.Token));

        Assert.False(Directory.Exists(output));
        Assert.Empty(Directory.GetDirectories(workspace.Data, "ieseo-sub-*"));
    }

    [Fact]
    public void The_real_runner_returns_what_a_program_says_and_ends_one_that_takes_too_long()
    {
        using var workspace = new TempWorkspace();
        var said = OperatingSystem.IsWindows()
            ? YtDlpProcessRunner.Instance.Run("cmd.exe", ["/c", "echo", "ok"], CancellationToken.None)
            : YtDlpProcessRunner.Instance.Run("/bin/sh", ["-c", "echo ok"], CancellationToken.None);
        Assert.Equal((0, "ok", ""), (said.ExitCode, said.StdOut.Trim(), said.StdErr));

        var clock = Stopwatch.StartNew();
        var slow = RunStarter(new YtDlpProcessRunner { TimeoutMilliseconds = 500 }, Path.Combine(workspace.Data, "slow.part"), CancellationToken.None);
        Assert.Equal(YtDlpErrors.TimedOut, YtDlpErrors.Describe(slow.StdErr));
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(20), $"it took {clock.Elapsed}");
    }

    // Like yt-dlp.exe, a program that only starts the one that works: that one keeps the file open for a minute.
    private static YtDlpRun RunStarter(YtDlpProcessRunner runner, string file, CancellationToken cancel)
        => OperatingSystem.IsWindows()
            ? runner.Run("cmd.exe", ["/c", "ping", "-n", "2", "127.0.0.1", ">nul", "&", "ping", "-n", "60", "127.0.0.1", ">", file], cancel)
            : runner.Run("/bin/sh", ["-c", "sleep 1; sleep 60 > \"$0\"; true", file], cancel);

    private sealed class HangingRunner(string infoJson) : IYtDlpRunner
    {
        public YtDlpRun Run(string executable, IReadOnlyList<string> arguments, CancellationToken cancel)
            => arguments.Contains("-J")
                ? new YtDlpRun(0, infoJson, "")
                : RunStarter(YtDlpProcessRunner.Instance, Path.Combine(arguments[arguments.ToList().IndexOf("-P") + 1], "subtitles.vtt.part"), cancel);
    }

    private sealed class ExplodingRunner(string badId, IYtDlpRunner inner) : IYtDlpRunner
    {
        public YtDlpRun Run(string executable, IReadOnlyList<string> arguments, CancellationToken cancel)
            => arguments.Any(argument => argument.EndsWith(badId, StringComparison.Ordinal))
                ? throw new ArgumentException("boom")
                : inner.Run(executable, arguments, cancel);
    }

    private static string Json(string language, string? manual, string? auto, string title)
    {
        var subtitles = manual is null ? "{}" : $$"""{"{{manual}}":[{"ext":"vtt","url":"https://example.invalid/s"}]}""";
        var captions = auto is null ? "{}" : $$"""{"{{auto}}":[{"ext":"vtt","url":"https://example.invalid/a"}]}""";
        return $$"""{"id":"AAAAAAAAAAA","title":"{{title}}","language":"{{language}}","subtitles":{{subtitles}},"automatic_captions":{{captions}}}""";
    }

    private sealed class FakeRunner : IYtDlpRunner
    {
        private readonly YtDlpRun? _info;
        private readonly Dictionary<string, string> _files = [];
        private int _running;
        private int _maxConcurrent;

        public FakeRunner(string infoJson, params (string Lang, string Content)[] files)
        {
            _info = new YtDlpRun(0, infoJson, "");
            _files = files.ToDictionary(file => file.Lang, file => file.Content);
        }

        public FakeRunner(YtDlpRun info) => _info = info;

        public List<IReadOnlyList<string>> Calls { get; } = [];

        public int SubtitleExitCode { get; init; }

        public TimeSpan Delay { get; init; }

        public Action? SubtitlesArrived { get; init; }

        public int MaxConcurrent => _maxConcurrent;

        public YtDlpRun Run(string executable, IReadOnlyList<string> arguments, CancellationToken cancel)
        {
            var running = Interlocked.Increment(ref _running);
            int seen;
            do
            {
                seen = _maxConcurrent;
            }
            while (running > seen && Interlocked.CompareExchange(ref _maxConcurrent, running, seen) != seen);

            try
            {
                lock (Calls)
                {
                    Calls.Add(arguments);
                }

                if (Delay > TimeSpan.Zero)
                {
                    Thread.Sleep(Delay);
                }

                if (arguments.Contains("-J"))
                {
                    return _info!;
                }

                if (SubtitleExitCode != 0)
                {
                    return new YtDlpRun(SubtitleExitCode, "", "ERROR");
                }

                var lang = arguments[arguments.ToList().IndexOf("--sub-langs") + 1];
                var folder = arguments[arguments.ToList().IndexOf("-P") + 1];
                if (_files.TryGetValue(lang, out var content))
                {
                    File.WriteAllText(Path.Combine(folder, $"AAAAAAAAAAA.{lang}.vtt"), content);
                }

                SubtitlesArrived?.Invoke();
                return new YtDlpRun(0, "", "");
            }
            finally
            {
                Interlocked.Decrement(ref _running);
            }
        }
    }
}
