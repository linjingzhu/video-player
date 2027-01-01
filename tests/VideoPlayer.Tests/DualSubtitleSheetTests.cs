using VideoPlayer.Core.Playback;
using VideoPlayer.Core.Shell;
using VideoPlayer.Core.Subtitles;

namespace VideoPlayer.Tests;

public class DualSubtitleSheetTests
{
    [Fact]
    public void Sheet_copy_and_tokens_match_confirmed_dual_subs()
    {
        var sheet = PlayerShell.Boot().Subtitles;
        Assert.False(sheet.Open);
        Assert.Equal("자막", sheet.Title);
        Assert.Equal(UiCopy.Subtitles, sheet.Title);
        Assert.DoesNotContain("subtitle", sheet.Title, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("보조 자막 (상단)", sheet.SecondaryHeading);
        Assert.Equal("주 자막 (하단)", sheet.PrimaryHeading);
        Assert.Equal("꺼짐", sheet.OffLabel);
        Assert.True(sheet.PrimaryIsBottom);
        Assert.True(sheet.SecondaryIsTop);
        Assert.False(sheet.CcOpensSheet);
        Assert.True(sheet.CcNeverOpensSheet);
        Assert.True(sheet.OpensFromViewMenuOnly);
        Assert.False(sheet.CcHasLongPress);
        Assert.False(sheet.HasDelaySheet);
        Assert.True(sheet.SecondaryNeverAutoOn);
        Assert.Equal("#1C1C1E", sheet.PanelColor);
        Assert.Equal("#000000", sheet.BackgroundColor);
        Assert.Equal("#D1D1D6", sheet.AccentColor);
        Assert.Equal(SkinA.Panel, sheet.PanelColor);
        Assert.Equal(8, sheet.PanelRadius);
        Assert.True(SkinA.NoMockCaptionSentences);
        Assert.Equal("자막 표시", UiCopy.Captions);
    }

    private static readonly MediaSubtitleTrack[] InTheVideo =
    [
        new(1, "kor", "본편 자막", Embedded: true),
        new(2, "eng", null, Embedded: true)
    ];

    [Fact]
    public void A_subtitle_inside_the_video_has_a_row_and_the_tick_while_it_shows()
    {
        var sheet = new SubtitleSheetState();
        var rows = sheet.Rows(secondary: false, InTheVideo, showing: 1);
        Assert.Equal(new[] { "꺼짐", "내장 1: 한국어 · 본편 자막", "내장 2: 영어" }, rows.Select(row => row.Label));
        Assert.Equal(new int?[] { null, 1, 2 }, rows.Select(row => row.TrackId));
        Assert.Equal(1, Assert.Single(rows, row => row.Selected).TrackId);

        // The other list shows nothing, and only there is 꺼짐 true.
        Assert.Equal("꺼짐", Assert.Single(sheet.Rows(secondary: true, InTheVideo, showing: null), row => row.Selected).Label);
        Assert.Equal("내장 3: 언어 정보 없음", SubtitleSheetState.EmbeddedLabel(new MediaSubtitleTrack(3, "und", " ", Embedded: true)));
    }

    [Fact]
    public void The_tick_follows_what_the_player_shows_and_not_the_file_chosen_before()
    {
        var sheet = new SubtitleSheetState();
        sheet.Bind(["/영상/드라마.ko.srt"], null);
        sheet.SelectPrimary("/영상/드라마.ko.srt");

        // A file gets a track number of its own in the player, after those inside the video.
        Assert.Equal("드라마.ko.srt", Assert.Single(sheet.Rows(secondary: false, InTheVideo, showing: 3), row => row.Selected).Label);
        Assert.Equal(2, Assert.Single(sheet.Rows(secondary: false, InTheVideo, showing: 2), row => row.Selected).TrackId);
        Assert.Equal("꺼짐", Assert.Single(sheet.Rows(secondary: false, InTheVideo, showing: null), row => row.Selected).Label);
    }

    [Fact]
    public void A_row_says_its_list_its_subtitle_and_whether_it_is_the_chosen_one()
    {
        var sheet = new SubtitleSheetState();
        sheet.Bind(["/영상/드라마.en.srt"], null);
        var rows = sheet.Rows(secondary: true, [], showing: null);
        Assert.Equal("보조 자막 · 꺼짐, 선택됨", SubtitleSheetState.SpokenName(rows[0], secondary: true));
        Assert.Equal("보조 자막 · 드라마.en.srt", SubtitleSheetState.SpokenName(rows[1], secondary: true));
        Assert.Equal("주 자막 · 꺼짐, 선택됨", SubtitleSheetState.SpokenName(rows[0], secondary: false));
    }

    [Fact]
    public void A_long_file_name_loses_its_middle_and_keeps_the_end_that_names_the_language()
    {
        const string name = "아주 긴 제목의 드라마 시즌 1 에피소드 01 1080p WEB-DL 한글 자막 수정본.ko.srt";
        var shown = new SubtitleTrackRow(name, "/영상/" + name, false, false).ShortLabel;
        Assert.StartsWith("아주 긴 제목의 드라마", shown, StringComparison.Ordinal);
        Assert.EndsWith("수정본.ko.srt", shown, StringComparison.Ordinal);
        Assert.InRange(shown.Length, 1, name.Length - 1);
        Assert.Equal("드라마.ko.srt", new SubtitleTrackRow("드라마.ko.srt", "/영상/드라마.ko.srt", false, false).ShortLabel);
    }

    [Fact]
    public void Looking_again_for_subtitle_files_finds_a_new_one_and_leaves_the_sheets_as_they_are()
    {
        using var workspace = new TempWorkspace();
        var session = new PlaybackSession(new FakeMediaEngine(), workspace.Data);
        session.Open(workspace.File("드라마.mkv", [1]));
        session.OpenCaptureSheet();
        File.WriteAllText(Path.Combine(workspace.Root, "드라마.ko.srt"), "1\n00:00:00,000 --> 00:00:01,000\n안녕\n");

        session.RefreshSubtitleFiles();

        Assert.Single(session.Shell.Subtitles.AvailablePaths);
        Assert.False(session.Shell.Subtitles.Open);
        Assert.True(session.Shell.Capture.Open);
    }

    [Fact]
    public void An_address_does_not_go_on_offering_the_subtitles_of_the_video_before()
    {
        using var workspace = new TempWorkspace();
        File.WriteAllText(Path.Combine(workspace.Root, "드라마.ko.srt"), "1\n00:00:00,000 --> 00:00:01,000\n안녕\n");
        var session = new PlaybackSession(new FakeMediaEngine(), workspace.Data);
        session.Open(workspace.File("드라마.mkv", [1]));
        session.OpenSubtitleSheet();
        Assert.Single(session.Shell.Subtitles.AvailablePaths);

        Assert.True(session.OpenUrl("https://example.com/video.mp4").Success);

        Assert.Empty(session.Shell.Subtitles.AvailablePaths);
        Assert.False(session.Shell.Subtitles.Open);
    }

    [Fact]
    public void Existing_sidecar_rules_still_load_primary()
    {
        using var workspace = new TempWorkspace();
        var video = workspace.File("드라마.mkv", [1]);
        File.WriteAllText(Path.Combine(workspace.Root, "드라마.ko.srt"), """
            1
            00:00:00,000 --> 00:00:02,000
            한글
            """);
        File.WriteAllText(Path.Combine(workspace.Root, "드라마.en.srt"), """
            1
            00:00:00,000 --> 00:00:02,000
            Hello
            """);
        var session = new PlaybackSession(new FakeMediaEngine(), workspace.Data);
        session.Open(video);
        session.Tick(DateTimeOffset.UtcNow);

        Assert.Equal("한글", session.Shell.OverlaySubtitle);
        Assert.Equal("", session.Shell.OverlaySecondarySubtitle);
        Assert.Contains(session.Shell.Subtitles.AvailablePaths, path => path.EndsWith("드라마.ko.srt", StringComparison.Ordinal));
        Assert.Contains(session.Shell.Subtitles.AvailablePaths, path => path.EndsWith("드라마.en.srt", StringComparison.Ordinal));
        Assert.True(SubtitleLocator.IsEnglishSidecar(session.Shell.Subtitles.SuggestedSecondaryPath));
        Assert.Null(session.Shell.Subtitles.SecondaryPath);
        Assert.Equal("드라마.en.srt", session.Shell.Subtitles.SecondaryRows.First(row => row.Suggested).Label);
    }

    [Fact]
    public void Primary_prefers_ko_srt_then_existing_autoload()
    {
        using var workspace = new TempWorkspace();
        var video = workspace.File("드라마.mkv", [1]);
        File.WriteAllText(Path.Combine(workspace.Root, "드라마.srt"), """
            1
            00:00:00,000 --> 00:00:02,000
            기본
            """);
        File.WriteAllText(Path.Combine(workspace.Root, "드라마.ko.srt"), """
            1
            00:00:00,000 --> 00:00:02,000
            한글
            """);
        File.WriteAllText(Path.Combine(workspace.Root, "드라마.en.srt"), """
            1
            00:00:00,000 --> 00:00:02,000
            Hello
            """);
        var engine = new FakeMediaEngine();
        var session = new PlaybackSession(engine, workspace.Data);
        session.Open(video);
        session.Tick(DateTimeOffset.UtcNow);
        Assert.Equal("한글", session.Shell.OverlaySubtitle);
        Assert.EndsWith("드라마.ko.srt", session.Shell.Subtitles.PrimaryPath, StringComparison.Ordinal);
        // The player is told to show the ticked file, whatever it would have picked itself.
        Assert.Equal(session.Shell.Subtitles.PrimaryPath, engine.SelectedSubtitlePath);
        Assert.Null(session.Shell.Subtitles.SecondaryPath);
        Assert.True(session.Shell.Subtitles.SecondaryNeverAutoOn);
    }

    [Fact]
    public void Stem_srt_and_smi_remain_primary_sidecars()
    {
        using var workspace = new TempWorkspace();
        var video = workspace.File("S01E01.mkv", [1]);
        File.WriteAllText(Path.Combine(workspace.Root, "S01E01.srt"), "1\n00:00:00,000 --> 00:00:01,000\n안녕\n");
        File.WriteAllText(Path.Combine(workspace.Root, "S01E01.smi"), "<SAMI><BODY><SYNC Start=0>안녕</BODY>");
        var found = SubtitleLocator.FindSidecars(video);
        Assert.Equal(2, found.Count);
        Assert.DoesNotContain(found, path => path.Contains(".en.", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(SubtitleLocator.SidecarFileNames("S01E01"), name => name == "S01E01.srt");
        Assert.Contains(SubtitleLocator.SidecarFileNames("S01E01"), name => name == "S01E01.smi");
        Assert.Contains(SubtitleLocator.SidecarFileNames("S01E01"), name => name == "S01E01.ko.srt");
    }

    [Fact]
    public void View_menu_opens_sheet_cc_toggles_primary_only()
    {
        using var workspace = new TempWorkspace();
        var video = workspace.File("드라마.mkv", [1]);
        File.WriteAllText(Path.Combine(workspace.Root, "드라마.ko.srt"), """
            1
            00:00:00,000 --> 00:00:02,000
            주자막
            """);
        File.WriteAllText(Path.Combine(workspace.Root, "드라마.en.srt"), """
            1
            00:00:00,000 --> 00:00:02,000
            top line
            """);
        var session = new PlaybackSession(new FakeMediaEngine(), workspace.Data);
        session.Open(video);
        session.OpenSubtitleSheet();
        Assert.True(session.Shell.Subtitles.Open);
        Assert.Equal("자막", session.Shell.Subtitles.Title);

        session.SelectSecondarySubtitle(session.Shell.Subtitles.SuggestedSecondaryPath);
        session.Tick(DateTimeOffset.UtcNow);
        Assert.Equal("주자막", session.Shell.OverlaySubtitle);
        Assert.Equal("top line", session.Shell.OverlaySecondarySubtitle);

        var sheetWasOpen = session.Shell.Subtitles.Open;
        session.ToggleCaptions();
        session.Tick(DateTimeOffset.UtcNow);
        Assert.False(session.Shell.Transport.CaptionsOn);
        Assert.Equal("", session.Shell.OverlaySubtitle);
        Assert.Equal("top line", session.Shell.OverlaySecondarySubtitle);
        Assert.Equal(sheetWasOpen, session.Shell.Subtitles.Open);
        Assert.False(session.Shell.Subtitles.CcOpensSheet);

        session.ToggleCaptions();
        session.Tick(DateTimeOffset.UtcNow);
        Assert.Equal("주자막", session.Shell.OverlaySubtitle);
        Assert.Equal("top line", session.Shell.OverlaySecondarySubtitle);
    }

    [Fact]
    public void Off_rows_clear_the_matching_track()
    {
        using var workspace = new TempWorkspace();
        var video = workspace.File("clip.mkv", [1]);
        File.WriteAllText(Path.Combine(workspace.Root, "clip.srt"), """
            1
            00:00:00,000 --> 00:00:02,000
            아래
            """);
        File.WriteAllText(Path.Combine(workspace.Root, "clip.en.srt"), """
            1
            00:00:00,000 --> 00:00:02,000
            above
            """);
        var session = new PlaybackSession(new FakeMediaEngine(), workspace.Data);
        session.Open(video);
        session.SelectSecondarySubtitle(session.Shell.Subtitles.SuggestedSecondaryPath);
        session.Tick(DateTimeOffset.UtcNow);
        Assert.Equal("아래", session.Shell.OverlaySubtitle);
        Assert.Equal("above", session.Shell.OverlaySecondarySubtitle);

        session.SelectPrimarySubtitle(null);
        session.SelectSecondarySubtitle(null);
        session.Tick(DateTimeOffset.UtcNow);
        Assert.Equal("", session.Shell.OverlaySubtitle);
        Assert.Equal("", session.Shell.OverlaySecondarySubtitle);
        Assert.True(session.Shell.Subtitles.PrimaryRows[0].Selected);
        Assert.True(session.Shell.Subtitles.SecondaryRows[0].Selected);
        Assert.Equal("꺼짐", session.Shell.Subtitles.PrimaryRows[0].Label);
    }

    [Fact]
    public void Cc_toggle_does_not_open_sheet_and_is_off_the_bar()
    {
        var order = PlayerShell.Boot().Transport.Order;
        Assert.DoesNotContain(TransportControl.Captions, order);
        Assert.DoesNotContain(TransportControl.Fullscreen, order);
        Assert.Equal(TransportControl.Hamburger, order[^1]);
        Assert.Contains("자막 표시", UiCopy.ViewMenuItems);
        Assert.False(PlayerShell.Boot().Transport.CaptionsOnBar);
        Assert.DoesNotContain("SubtitleSheet", Enum.GetNames<TransportControl>());
        Assert.DoesNotContain("Delay", Enum.GetNames<TransportControl>());
        Assert.False(PlayerShell.Boot().Subtitles.HasDelaySheet);
        Assert.False(PlayerShell.Boot().Subtitles.CcHasLongPress);
        using var workspace = new TempWorkspace();
        var session = new PlaybackSession(new FakeMediaEngine(), workspace.Data);
        Assert.False(session.Shell.Subtitles.Open);
        session.ToggleCaptions();
        Assert.False(session.Shell.Subtitles.Open);
        Assert.False(session.Shell.Transport.CaptionsOn);
        session.OpenSubtitleSheet();
        Assert.True(session.Shell.Subtitles.Open);
        session.ToggleCaptions();
        Assert.True(session.Shell.Subtitles.Open);
        Assert.True(session.Shell.Subtitles.CcNeverOpensSheet);
        Assert.True(session.Shell.Subtitles.OpensFromViewMenuOnly);
    }
}
