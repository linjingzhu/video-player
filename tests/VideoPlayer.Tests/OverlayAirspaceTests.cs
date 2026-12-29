namespace VideoPlayer.Tests;

// Answers: is everything that has to be seen over the picture placed in windows of its own, not behind the video panel,
// and are those windows small? The native video panel paints above the WPF content of its own window, so a sheet or notice
// placed there exists in the UI tree (and the screen reader finds it) yet nobody can see it. Source-text checks only: the
// picture itself has to be looked at on a real screen (a window capture does not show this), and the size problem below was
// found by measuring the running app on a 4K screen.
public class OverlayAirspaceTests
{
    private static readonly string[] SeenOverTheVideo =
    {
        "OverlaySkip", "VideoOverlayStack", "NextCtaPanel", "CaptureBanner", "CaptureSheet",
        "JumpSecondsOverlay", "JumpSecondsSheet", "SubtitleSheet", "ClipBanner", "ClipOverlay", "ClipSheet",
    };

    private static readonly string[] Popups =
    {
        "OverlayTopPopup", "OverlayBottomRightPopup", "OverlayTopRightPopup", "OverlayRightPopup", "OverlayCenterPopup",
    };

    private static string Xaml()
        => RepoSources.Read(Path.Combine("src", "VideoPlayer.App", "MainWindow.xaml"));

    private static string Overlay()
        => RepoSources.Read(Path.Combine("src", "VideoPlayer.App", "MainWindow.Overlay.cs"));

    private static (int Start, int End) PopupSpan(string xaml)
    {
        var start = xaml.IndexOf($"<Popup x:Name=\"{Popups[0]}\"", StringComparison.Ordinal);
        Assert.True(start > 0, "the overlay popups are missing from MainWindow.xaml");
        var last = xaml.IndexOf($"<Popup x:Name=\"{Popups[^1]}\"", StringComparison.Ordinal);
        Assert.True(last > start);
        var end = xaml.IndexOf("</Popup>", last, StringComparison.Ordinal);
        Assert.True(end > last);
        return (start, end);
    }

    private static string Tag(string xaml, string element, string name)
    {
        var at = xaml.IndexOf($"<{element} x:Name=\"{name}\"", StringComparison.Ordinal);
        Assert.True(at > 0, $"{name} is missing");
        return xaml[at..xaml.IndexOf('>', at)];
    }

    [Fact]
    public void Sheets_and_notices_live_in_the_overlay_popups()
    {
        var xaml = Xaml();
        var (start, end) = PopupSpan(xaml);
        foreach (var name in SeenOverTheVideo)
        {
            var at = xaml.IndexOf($"x:Name=\"{name}\"", StringComparison.Ordinal);
            Assert.True(at > start && at < end, $"{name} must be inside an overlay popup, not behind the video panel");
        }
    }

    [Fact]
    public void The_subtitle_text_blocks_stay_out_of_the_popups_because_mpv_draws_the_subtitles()
    {
        var xaml = Xaml();
        var (start, end) = PopupSpan(xaml);
        foreach (var name in new[] { "OverlaySubtitle", "OverlaySecondarySubtitle" })
        {
            var at = xaml.IndexOf($"x:Name=\"{name}\"", StringComparison.Ordinal);
            Assert.True(at > 0 && (at < start || at > end), $"{name} would show every cue twice if it moved into a popup");
        }
    }

    [Fact]
    public void There_are_several_small_popups_placed_by_their_own_size_and_none_as_big_as_the_picture()
    {
        // Measured on a 4K screen: one transparent popup the size of a maximized stage (8 million pixels) is cut down by WPF
        // to about 6.2 million, so the sheet was clipped and, maximized, the popup was put on the monitor to the left.
        var xaml = Xaml();
        foreach (var popup in Popups)
        {
            var tag = Tag(xaml, "Popup", popup);
            Assert.Contains("Placement=\"Relative\"", tag, StringComparison.Ordinal);
        }

        foreach (var layer in new[] { "OverlayTopLayer", "OverlayBottomRightLayer", "OverlayTopRightLayer", "OverlayRightLayer", "OverlayCenterLayer" })
        {
            var tag = Tag(xaml, "Grid", layer);
            Assert.DoesNotContain("Width=", tag, StringComparison.Ordinal);
            Assert.DoesNotContain("Height=", tag, StringComparison.Ordinal);
        }

        var code = Overlay();
        Assert.DoesNotContain("Layer.Width", code, StringComparison.Ordinal);
        Assert.DoesNotContain("Layer.Height", code, StringComparison.Ordinal);
        Assert.DoesNotMatch(@"\bOverlayPopup\b", xaml);
        Assert.DoesNotMatch(@"\bOverlayPopup\b", code);
    }

    [Fact]
    public void Each_popup_is_placed_inside_the_picture_area_without_the_resize_strip()
    {
        // The stage keeps a thin padding strip so WindowChrome can resize from it; a popup over that strip would take the
        // clicks meant for resizing.
        var code = Overlay();
        // Relative placement with offsets set before the popup opens, like the floating controller: a popup placed by a custom
        // callback was created on the monitor to the left when the window was maximized and drew at 100% scale, too small.
        Assert.DoesNotContain("CustomPopupPlacementCallback", code, StringComparison.Ordinal);
        Assert.Contains("VideoHostBorder.Padding", code, StringComparison.Ordinal);
        Assert.Contains("VideoHostBorder.ActualWidth - pad.Left - pad.Right", code, StringComparison.Ordinal);
        Assert.Contains("VideoHostBorder.ActualHeight - pad.Top - pad.Bottom", code, StringComparison.Ordinal);
        Assert.Contains("popup.HorizontalOffset = stage.X + pad.Left + spot.X;", code, StringComparison.Ordinal);
        Assert.Contains("popup.VerticalOffset = stage.Y + pad.Top + spot.Y;", code, StringComparison.Ordinal);
        // Relative to the window root (like the controller), not to the picture area: measured at x=-300 and maximized, a popup
        // placed against a target that begins on another monitor was opened at 100% scale.
        foreach (var popup in Popups)
        {
            Assert.Contains("PlacementTarget=\"{Binding ElementName=PlayerRoot}\"", Tag(Xaml(), "Popup", popup), StringComparison.Ordinal);
        }
        foreach (var popup in Popups)
        {
            Assert.Contains($"({popup}, ", code, StringComparison.Ordinal);
        }

        // Seen in the running app: 다음 화 was open but not painted, because the popup opened before its new content was measured.
        Assert.Matches(@"UpdateLayout\(\);\s+PlaceOverlays\(\);\s+SetOverlayOpen\(", code);

        // The offsets are set before the popups open.
        Assert.True(code.IndexOf("PlaceOverlays();", code.IndexOf("private void UpdateOverlayPopup", StringComparison.Ordinal), StringComparison.Ordinal)
                    < code.IndexOf("SetOverlayOpen(OverlayTopPopup", StringComparison.Ordinal));

        // Resize, maximize, fullscreen and a change in what the popup holds must place it again at once.
        var chrome = RepoSources.Read(Path.Combine("src", "VideoPlayer.App", "MainWindow.FloatingChrome.cs"));
        Assert.Contains("VideoHostBorder.SizeChanged += (_, _) => { PlaceFloatingTransport(); UpdateOverlayPopup(); };", chrome, StringComparison.Ordinal);
        Assert.Contains("StateChanged += (_, _) => { ApplyStageEdgeInset(); UpdateOverlayPopup(); };", chrome, StringComparison.Ordinal);
        Assert.Contains("InitOverlayPopups();", chrome, StringComparison.Ordinal);
        Assert.Contains("layer.SizeChanged += (_, _) => PlaceOverlays();", code, StringComparison.Ordinal);
        Assert.Contains("MatchPopupScale(layer);", code, StringComparison.Ordinal);
    }

    [Fact]
    public void The_popups_open_only_while_something_in_them_shows_and_the_window_is_active()
    {
        var code = Overlay();
        Assert.Contains("IsActive", code, StringComparison.Ordinal);
        Assert.Contains("WindowState != WindowState.Minimized", code, StringComparison.Ordinal);
        Assert.Contains("VideoHostBorder.IsVisible", code, StringComparison.Ordinal);
        foreach (var popup in Popups)
        {
            Assert.Contains($"SetOverlayOpen({popup}, host &&", code, StringComparison.Ordinal);
        }

        foreach (var name in new[] { "ClipOverlay", "CaptureSheet", "SubtitleSheet", "JumpSecondsOverlay", "ClipBanner", "CaptureBanner", "NextCtaPanel", "OverlaySkip" })
        {
            Assert.Contains($"{name}.Visibility == Visibility.Visible", code, StringComparison.Ordinal);
            Assert.Matches($@"Shown\([^)]*\b{name}\b", code);
        }

        var main = RepoSources.Read(Path.Combine("src", "VideoPlayer.App", "MainWindow.xaml.cs"));
        Assert.Contains("UpdateOverlayPopup();", main, StringComparison.Ordinal);
    }

    [Fact]
    public void Nothing_in_the_overlay_covers_the_caption_bar_buttons()
    {
        // Seen on a real screen: the capture sheet hangs from the top right and sat over 퀵메뉴 and the window buttons. Its shadow
        // takes clicks as well, so the popup itself starts below them.
        var code = Overlay();
        Assert.Contains("new Point(area.Width - size.Width, _captionInPopup ? CaptionHeight * Ui : (SheetGap - 8) * Ui)", code, StringComparison.Ordinal);
        Assert.Matches("x:Name=\"CaptureSheet\"[^>]*Margin=\"24,8,24,24\"", RepoSources.Read(Path.Combine("src", "VideoPlayer.App", "MainWindow.xaml")));
        Assert.Contains("_captionInPopup ? Math.Max(0, (CaptionHeight * Ui) + 8 - (margin * Ui)) : 0", code, StringComparison.Ordinal);
    }

    [Fact]
    public void The_title_bar_coming_and_going_moves_a_popup_and_never_resizes_what_it_holds()
    {
        // Seen in the running app: the popup opened with a 16px margin, got 40px a moment later when the title bar floated,
        // and went on drawing at its first size, so the status text was cut in half for the whole video.
        Assert.DoesNotContain(".Margin =", Overlay(), StringComparison.Ordinal);
    }

    [Fact]
    public void Two_notices_lie_under_each_other_and_none_is_wider_than_the_picture()
    {
        // Seen in the running app: "반복을 껐습니다." was drawn in the middle of the screenshot notice.
        var xaml = Xaml();
        var layer = xaml.IndexOf("x:Name=\"OverlayTopLayer\"", StringComparison.Ordinal);
        var stack = xaml.IndexOf("<StackPanel", layer, StringComparison.Ordinal);
        Assert.InRange(xaml.IndexOf("x:Name=\"CaptureBanner\"", layer, StringComparison.Ordinal), stack, int.MaxValue);
        Assert.Contains("CaptureBanner.MaxWidth = ClipBanner.MaxWidth = ", Overlay(), StringComparison.Ordinal);
        foreach (var text in new[] { "CaptureBannerText", "ClipBannerText" })
        {
            Assert.Contains("TextWrapping=\"Wrap\"", Tag(xaml, "TextBlock", text), StringComparison.Ordinal);
        }
    }

    [Fact]
    public void A_button_with_no_fill_in_the_overlay_sits_on_a_nearly_clear_backing_so_the_mouse_does_not_fall_through()
    {
        // Seen in the running app: WindowFromPoint over the 다음 화 and 취소 buttons answered with the video panel, not
        // the overlay window, so a click there would have paused the video instead of going to the next episode.
        var tag = Tag(Xaml(), "StackPanel", "NextCtaPanel");
        Assert.Contains("Background=\"{StaticResource SkinAHitTestBrush}\"", tag, StringComparison.Ordinal);
    }

    [Fact]
    public void A_keyboard_user_is_taken_into_an_open_sheet_and_back_out_because_tab_never_crosses_a_popup_window()
    {
        // Seen in the running app: with the clip sheet open, Tab from the controller cycled seek bar, buttons and volume
        // forever and never reached 저장, 취소 or the format chips (the sheet is a separate window now).
        var main = RepoSources.Read(Path.Combine("src", "VideoPlayer.App", "MainWindow.xaml.cs"));
        Assert.Contains("e.Key == Key.Tab", main, StringComparison.Ordinal);
        Assert.Contains("EnterOverlayWithTab(", main, StringComparison.Ordinal);

        var code = Overlay();
        Assert.Contains("OpenSheet()", code, StringComparison.Ordinal);
        Assert.Contains("sheet.MoveFocus(", code, StringComparison.Ordinal);
        Assert.Contains("FocusNavigationDirection.First", code, StringComparison.Ordinal);
        Assert.Contains("FocusNavigationDirection.Last", code, StringComparison.Ordinal);
        foreach (var sheet in new[] { "ClipSheet", "CaptureSheet", "JumpSecondsSheet", "SubtitleSheet" })
        {
            Assert.Matches($@"(return |\? ){sheet}\b", code);
        }

        // When the sheet closes with the keyboard inside it, the keys go back to the player.
        Assert.Contains("hadKeyboardFocus", code, StringComparison.Ordinal);
        Assert.Contains("FocusStage()", code, StringComparison.Ordinal);

        // Inside a sheet Tab goes round (Esc closes it) instead of running off the end of the popup window.
        var xaml = Xaml();
        foreach (var layer in new[] { "OverlayTopLayer", "OverlayBottomRightLayer", "OverlayTopRightLayer", "OverlayRightLayer", "OverlayCenterLayer" })
        {
            Assert.Contains("KeyboardNavigation.TabNavigation=\"Cycle\"", Tag(xaml, "Grid", layer), StringComparison.Ordinal);
        }
    }

    [Fact]
    public void A_click_on_the_picture_closes_the_clip_or_skip_seconds_sheet_instead_of_pausing_because_there_is_no_dim_layer()
    {
        // The dim layer that used to catch "click outside to close" was as big as the picture, which a popup cannot be.
        var xaml = Xaml();
        foreach (var name in new[] { "ClipOverlay", "JumpSecondsOverlay" })
        {
            var tag = Tag(xaml, name == "ClipOverlay" ? "Grid" : "Border", name);
            Assert.DoesNotContain("#66000000", tag, StringComparison.Ordinal);
            Assert.DoesNotContain("MouseLeftButtonDown", tag, StringComparison.Ordinal);
        }

        var main = RepoSources.Read(Path.Combine("src", "VideoPlayer.App", "MainWindow.xaml.cs"));
        var click = main.IndexOf("private void Video_Click", StringComparison.Ordinal);
        Assert.True(click > 0);
        var close = main.IndexOf("CloseSheetFromPictureClick()", click, StringComparison.Ordinal);
        var pause = main.IndexOf("_session.PlayPause();", click, StringComparison.Ordinal);
        Assert.True(close > click && close < pause, "an open sheet must be closed before the click can pause the video");

        var method = main.IndexOf("private bool CloseSheetFromPictureClick()", StringComparison.Ordinal);
        Assert.True(method > 0);
        var body = main[method..click];
        Assert.Contains("_session.Shell.Clip.Open", body, StringComparison.Ordinal);
        Assert.Contains("_session.CloseClipSheet();", body, StringComparison.Ordinal);
        Assert.Contains("_session.Shell.Jump.Open", body, StringComparison.Ordinal);
        Assert.Contains("_session.CloseJumpSecondsSheet();", body, StringComparison.Ordinal);

        // The native picture raises WinForms events, not WPF ones, so a click on it needs its own hook.
        var chrome = RepoSources.Read(Path.Combine("src", "VideoPlayer.App", "MainWindow.FloatingChrome.cs"));
        Assert.Contains("_engine.Host.MouseDown", chrome, StringComparison.Ordinal);
        Assert.Contains("CloseSheetFromPictureClick()", chrome, StringComparison.Ordinal);
    }
}
