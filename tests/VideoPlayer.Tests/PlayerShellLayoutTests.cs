using VideoPlayer.Core.Playback;
using VideoPlayer.Core.Series;
using VideoPlayer.Core.Shell;

namespace VideoPlayer.Tests;

public class PlayerShellLayoutTests
{
    [Fact]
    public void Playlist_is_collapsed_without_a_rail_until_opened()
    {
        var shell = PlayerShell.Boot();
        Assert.False(shell.Sidebar.Open);
        Assert.Equal(0, shell.Sidebar.RailWidthPx);
        Assert.Equal(0, ShellLayout.SidebarRailWidthPx);
        Assert.Equal(0, shell.Sidebar.ContentWidthPx);
        Assert.True(shell.VideoFullWidth);
        Assert.True(shell.VideoFullBleed);
        Assert.True(shell.NoLetterboxChrome);
        Assert.False(shell.CenterPlayIcon);
        Assert.Equal(52, ShellLayout.TransportHeightPx);
        Assert.Equal(SeriesOn.TransportHeightPx, ShellLayout.TransportHeightPx);

        shell.Sidebar.Open = true;
        Assert.Equal(280, shell.Sidebar.ContentWidthPx);
    }

    [Fact]
    public void Menus_are_quickmenu_as_view_with_file_under_hamburger()
    {
        var shell = PlayerShell.Boot();
        Assert.Equal(new[] { "퀵메뉴" }, shell.Menus);
        Assert.True(shell.HasHeaderUi);
        Assert.False(shell.Header.HasFileViewMenuBar);
        Assert.False(shell.Header.QuickMenuIsView);
        Assert.True(shell.Header.FileCommandsInHamburger);
        Assert.Equal(new[] { "파일 열기…", "주소로 열기", "폴더 열기", "다른 이름으로 저장", "프로그램 종료" }, UiCopy.FileMenuItems);
        Assert.Contains("주소로 열기", UiCopy.FileMenuItems);
        Assert.Contains("다른 이름으로 저장", UiCopy.FileMenuItems);
        Assert.Contains("-10초", UiCopy.ViewMenuItems);
        Assert.Contains("+10초", UiCopy.ViewMenuItems);
        Assert.Contains("이동 간격(초)", UiCopy.ViewMenuItems);
        Assert.Contains("연결 장치로 재생", UiCopy.ViewMenuItems);
        Assert.Contains("연결 끄기", UiCopy.CastLabels);
    }

    [Fact]
    public void Transport_is_rewind_play_stop_clear_ff_seek_volume_time_hamburger()
    {
        var order = PlayerShell.Boot().Transport.Order;
        Assert.Equal(
            new[]
            {
                TransportControl.Rewind,
                TransportControl.PlayPause,
                TransportControl.Stop,

                TransportControl.FastForward,
                TransportControl.Seek,
                TransportControl.Volume,
                TransportControl.Time,
                TransportControl.Hamburger
            },
            order);
        Assert.Equal("1.0x", UiCopy.SpeedDefault);
        Assert.Equal("자막 표시", UiCopy.Captions);
        Assert.Equal("지우기", UiCopy.Clear);
        Assert.False(PlayerShell.Boot().Transport.HasClear);
        Assert.False(PlayerShell.Boot().Transport.ClearImmediatelyRightOfStop);
        Assert.True(PlayerShell.Boot().Transport.ClearNeverMarksComplete);
        Assert.False(PlayerShell.Boot().Transport.HasEjectIcon);
        Assert.False(PlayerShell.Boot().Transport.CaptionsOnBar);
        Assert.False(PlayerShell.Boot().Transport.FullscreenOnBar);
        Assert.Contains("자막 표시", UiCopy.ViewMenuItems);
        Assert.False(PlayerShell.Boot().Transport.HasRecordButton);
        Assert.DoesNotContain("Record", Enum.GetNames<TransportControl>());
        Assert.False(PlayerShell.Boot().Transport.NextEpisodeTextOnBar);
        Assert.DoesNotContain("Capture", Enum.GetNames<TransportControl>());
        Assert.True(PlayerShell.Boot().Transport.HasStop);
    }

    [Fact]
    public void Next_episode_cta_is_overlay_end_region_only_not_on_transport()
    {
        var shell = PlayerShell.Boot();
        Assert.True(shell.NextEpisode.OverlayOnly);
        Assert.True(shell.NextEpisode.EndRegionOnly);
        Assert.False(shell.NextEpisode.OnTransport);
        Assert.False(shell.Transport.NextEpisodeTextOnBar);
        Assert.True(shell.Transport.NextEpisodeIconOnly);
        Assert.Equal(UiCopy.NextEpisodeIcon, shell.Transport.NextIcon);
        Assert.NotEqual(UiCopy.NextEpisode, shell.Transport.NextIcon);
        Assert.Equal("다음 화 >", shell.NextEpisode.Label);
        Assert.Equal("다음 화 >", UiCopy.NextEpisodeCta);
    }

    [Fact]
    public void Time_sits_on_the_transport_bar()
    {
        var shell = PlayerShell.Boot();
        Assert.False(shell.OverlayClock.AboveTransport);
        Assert.True(shell.OverlayClock.OnTransport);
        Assert.True(shell.Transport.TimeOnBar);
        Assert.Equal("00:00:00 / 00:00:00", shell.OverlayTime);
    }

    [Fact]
    public void Status_bar_is_hidden_until_a_failure_line()
    {
        var status = PlayerShell.Boot().Status;
        Assert.False(status.Visible);
        Assert.True(status.HideWhenIdle);
        Assert.True(status.FailureOnly);
        Assert.True(status.DashedSlot);
        Assert.Equal("", status.Text);

        status.Fail($"{UiCopy.Unsupported} · PRORES");
        Assert.True(status.Visible);
        Assert.StartsWith("미지원", status.Text);

        status.Clear();
        Assert.False(status.Visible);
        Assert.Equal("소프트웨어 재생", UiCopy.SoftwareFallback);

        status.Fail("   ");
        Assert.False(status.Visible);
        Assert.Equal("", StatusText.Format(DecodePath.Hardware, "h264", "aac"));
        Assert.True(StatusText.IsConfirmedFailureLine(StatusText.Unsupported("prores")));
        Assert.True(StatusText.IsConfirmedFailureLine(StatusText.SoftwareFallback("h264", "aac")));
    }

    [Fact]
    public void A_notice_leaves_the_playing_picture_once_it_has_been_read_and_a_lost_picture_keeps_its_reason()
    {
        using var workspace = new TempWorkspace();
        var engine = new FakeMediaEngine { FailHardware = true };
        var session = new PlaybackSession(engine, workspace.Data);
        var later = DateTimeOffset.UtcNow + StatusBarState.ReadingTime + TimeSpan.FromSeconds(1);

        session.Open(workspace.File("disc.iso", [1]));
        session.Tick(later);
        Assert.True(session.Shell.Status.Visible);

        session.Open(workspace.File("ok.mkv", [1]));
        session.Tick(DateTimeOffset.UtcNow);
        Assert.StartsWith(UiCopy.SoftwareFallback, session.Shell.Status.Text, StringComparison.Ordinal);
        session.Tick(later);
        Assert.False(session.Shell.Status.Visible);

        engine.RaisePlaybackFault(new PlaybackFault(true, false, "재생 실패 · 파일을 열 수 없습니다.", null, null));
        session.Tick(later);
        Assert.StartsWith(UiCopy.PlaybackFailed, session.Shell.Status.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void A_notice_that_could_not_be_seen_yet_keeps_its_whole_reading_time_and_then_leaves()
    {
        var status = new StatusBarState();
        status.Fail(UiCopy.SoftwareFallback);
        var back = DateTimeOffset.UtcNow.AddMinutes(5);

        status.Hold(back);
        status.Expire(back + StatusBarState.ReadingTime - TimeSpan.FromSeconds(1));
        Assert.True(status.Visible);

        status.Expire(back + StatusBarState.ReadingTime);
        Assert.False(status.Visible);
    }

    [Fact]
    public void A_codec_that_is_not_known_yet_is_not_named()
    {
        Assert.Equal("소프트웨어 재생 · H.264", StatusText.SoftwareFallback("h264", null));
        Assert.Equal("소프트웨어 재생", StatusText.SoftwareFallback(null, ""));
    }

    [Fact]
    public void Successful_open_clears_prior_failure_so_the_idle_bar_stays_hidden()
    {
        using var workspace = new TempWorkspace();
        var iso = workspace.File("disc.iso", [1]);
        var ok = workspace.File("ok.mkv", [1]);
        var session = new PlaybackSession(new FakeMediaEngine(), workspace.Data);

        session.Open(iso);
        Assert.True(session.Shell.Status.Visible);
        Assert.StartsWith("미지원", session.Shell.Status.Text);
        Assert.True(StatusText.IsConfirmedFailureLine(session.Shell.Status.Text));

        session.Open(ok);
        Assert.False(session.Shell.Status.Visible);
        Assert.Equal("", session.Shell.Status.Text);
    }

    [Fact]
    public void Fullscreen_b_is_overlay_cta_without_pin_or_center_play()
    {
        var shell = PlayerShell.Boot();
        shell.EnterFullscreen();
        Assert.Equal(ShellScreen.Fullscreen, shell.Screen);
        Assert.False(shell.Fullscreen.AlwaysOnTopPin);
        Assert.False(shell.Fullscreen.CenterPlayIcon);
        Assert.False(shell.Fullscreen.NextEpisodeTextOnBar);
        Assert.True(shell.Fullscreen.EndCtaIsOverlay);
        Assert.True(shell.Fullscreen.TransportIsFloatingOverlay);
        Assert.Equal(0.80, shell.Fullscreen.TransportOverlayOpacity);
        Assert.Equal(12, shell.Fullscreen.TransportInsetPx);
        Assert.Equal(8, shell.Fullscreen.TransportRadiusPx);
        Assert.Equal(new[] { "Enter", "F11" }, shell.Fullscreen.ToggleKeys);
        Assert.Equal(3, shell.Fullscreen.IdleHideSeconds);
        Assert.True(shell.Fullscreen.StageDoubleClickToggles);
        Assert.False(shell.Fullscreen.TransportDoubleClickToggles);
        Assert.False(shell.Fullscreen.MenuDoubleClickToggles);
        Assert.Equal(TimeSpan.FromSeconds(3), FullscreenChromeController.IdleHide);
        Assert.True(shell.NextEpisode.OverlayOnly);
        Assert.False(shell.NextEpisode.OnTransport);
        Assert.False(shell.CenterPlayIcon);
        Assert.True(shell.VideoFullBleed);
        Assert.True(shell.NoLetterboxChrome);
    }

    [Fact]
    public void Open_sidebar_exposes_one_resume_and_recent_series()
    {
        using var workspace = new TempWorkspace();
        var season = Path.Combine(workspace.Root, "S01");
        Directory.CreateDirectory(season);
        var first = Path.Combine(season, "S01E01.mkv");
        File.WriteAllBytes(first, [1]);
        var engine = new FakeMediaEngine { Duration = 80 };
        var session = new PlaybackSession(engine, workspace.Data);
        session.OpenSeriesFolder(workspace.Root);
        session.Open(first);
        session.SeekAbsolute(20);
        session.Checkpoint("pause");
        session.ToggleSidebar();

        Assert.True(session.Shell.Sidebar.Open);
        Assert.NotNull(session.Shell.Sidebar.Resume);
        Assert.Equal(first, session.Shell.Sidebar.Resume!.Path);
        Assert.Single(session.Shell.Sidebar.RecentSeries);
    }

    [Fact]
    public void Previous_and_next_icons_walk_the_flat_episode_list()
    {
        using var workspace = new TempWorkspace();
        var season = Path.Combine(workspace.Root, "S01");
        Directory.CreateDirectory(season);
        var first = Path.Combine(season, "S01E01.mkv");
        var second = Path.Combine(season, "S01E02.mkv");
        File.WriteAllBytes(first, [1]);
        File.WriteAllBytes(second, [2]);
        var engine = new FakeMediaEngine { Duration = 50 };
        var session = new PlaybackSession(engine, workspace.Data);
        session.OpenSeriesFolder(workspace.Root);
        session.Open(first);
        session.Tick(DateTimeOffset.UtcNow);

        Assert.False(session.Shell.Transport.HasPrevious);
        Assert.True(session.Shell.Transport.HasNext);
        Assert.True(session.Shell.Transport.NextEpisodeIconOnly);

        session.PlayNextEpisode();
        Assert.Equal(second, session.Current!.Value.Path);
        session.Tick(DateTimeOffset.UtcNow);
        Assert.True(session.Shell.Transport.HasPrevious);
        Assert.False(session.Shell.Transport.HasNext);

        session.PlayPreviousEpisode();
        Assert.Equal(first, session.Current!.Value.Path);
    }

    [Fact]
    public void Scanner_previous_episode_mirrors_next()
    {
        var episodes = new[]
        {
            new SeriesEpisode("/a/S01E01.mkv", 1, "S01E01.mkv", EpisodeParser.Parse("S01E01.mkv"), "S01"),
            new SeriesEpisode("/a/S01E02.mkv", 2, "S01E02.mkv", EpisodeParser.Parse("S01E02.mkv"), "S01")
        };
        Assert.Equal("/a/S01E02.mkv", SeriesScanner.NextEpisode(episodes, "/a/S01E01.mkv")!.Value.Path);
        Assert.Equal("/a/S01E01.mkv", SeriesScanner.PreviousEpisode(episodes, "/a/S01E02.mkv")!.Value.Path);
        Assert.Null(SeriesScanner.PreviousEpisode(episodes, "/a/S01E01.mkv"));
        Assert.Null(SeriesScanner.NextEpisode(episodes, "/a/S01E02.mkv"));
    }
}
