using System.Xml.Linq;
using VideoPlayer.Core.Playback;
using VideoPlayer.Core.Shell;

namespace VideoPlayer.Tests;

// Answers: can the player be used without a mouse and without seeing it? How long a notice stays and which words are news is decided in
// Core and tested here; that Tab, Esc and the notices are wired to it is read from the source. The picture tour presses the real keys
// and listens as a screen reader would; how a screen reader pronounces it is for people to judge.
public class KeyboardAndReaderTests
{
    private static readonly string[] Notices = ["StatusText", "OverlaySkip", "CaptureBannerText", "ClipBannerText"];

    [Theory]
    [InlineData(10, 4)]
    [InlineData(32, 4)]
    [InlineData(60, 7.5)]
    [InlineData(200, 10)]
    public void A_notice_stays_as_long_as_its_length_takes_to_read(int length, double seconds)
        => Assert.Equal(seconds, NoticeText.ReadingSeconds(new string('가', length)));

    [Fact]
    public void The_notice_after_marking_a_range_no_longer_leaves_after_four_seconds()
        => Assert.True(NoticeText.ReadingSeconds(string.Format(UiCopy.RangeStartSet, "00:00:12") + UiCopy.RangeClearHint) > 6);

    [Theory]
    [InlineData("캡처 중 · 120장 중 3장 · 취소는 Esc", "캡처 중 · 120장 중 4장 · 취소는 Esc", true)]
    [InlineData("유튜브 영상을 다운로드하는 중 · 취소는 Esc", "유튜브 영상을 다운로드하는 중 · 취소는 Esc · 5%", true)]
    [InlineData("유튜브 영상을 다운로드하는 중 · 취소는 Esc · 99%", "유튜브 영상을 저장했습니다.", false)]
    [InlineData("", "캡처 중 · 120장 중 1장 · 취소는 Esc", false)]
    public void Another_number_in_the_same_sentence_is_not_news(string before, string after, bool same)
        => Assert.Equal(same, NoticeText.SameWording(before, after));

    [Fact]
    public void Every_line_that_appears_by_itself_is_a_live_region_and_is_announced()
    {
        var window = XDocument.Parse(Read("src/VideoPlayer.App/MainWindow.xaml"));
        var announce = Read("src/VideoPlayer.App/MainWindow.Announce.cs");
        foreach (var name in Notices)
        {
            Assert.Equal(name == "StatusText" ? "Assertive" : "Polite", (string?)Named(window, name).Attribute("AutomationProperties.LiveSetting"));
        }

        string[] sheets = ["ClipSheetTitle", "CaptureSheetTitle", "SubtitleSheetTitle", "JumpSheetTitle"];
        Assert.All(sheets, name => Assert.Equal("Polite", (string?)Named(window, name).Attribute("AutomationProperties.LiveSetting")));
        foreach (var name in Notices.Concat(sheets).Concat(["CaptureCountText", "CaptureIntervalText", "ClipFpsText", "JumpSecondsValue"]))
        {
            Named(window, name);
            Assert.Contains(name, announce, StringComparison.Ordinal);
        }

        Assert.Contains("AddValueChanged(line,", announce, StringComparison.Ordinal);
        Assert.Contains("RaiseAutomationEvent(AutomationEvents.LiveRegionChanged)", announce, StringComparison.Ordinal);
        Assert.Contains("InitAnnouncements();", Read("src/VideoPlayer.App/MainWindow.xaml.cs"), StringComparison.Ordinal);
    }

    [Fact]
    public void The_reason_an_address_cannot_be_opened_is_announced_and_a_closed_dialog_is_not_kept()
    {
        var hint = Named(XDocument.Parse(Read("src/VideoPlayer.App/OpenUrlDialog.xaml")), "HintText");
        Assert.Equal("Polite", (string?)hint.Attribute("AutomationProperties.LiveSetting"));
        var code = Read("src/VideoPlayer.App/OpenUrlDialog.xaml.cs");
        Assert.Contains("MainWindow.Announce(HintText)", code, StringComparison.Ordinal);
        // A property descriptor holds on to the control for as long as the app runs.
        Assert.DoesNotContain("DependencyPropertyDescriptor", code, StringComparison.Ordinal);
    }

    // Answers: do M, L, I, O and the other letters work while the Korean keyboard is in 한글 mode? The tour presses one of them that way.
    [Fact]
    public void A_letter_that_went_to_the_input_method_first_is_the_same_shortcut()
    {
        var handler = KeyHandler();
        var typed = handler.IndexOf("if (e.Key == Key.ImeProcessed && e.ImeProcessedKey is not (Key.ImeProcessed or Key.None))", StringComparison.Ordinal);
        Assert.InRange(typed, 0, handler.IndexOf("_session.NoteActivity(", StringComparison.Ordinal));
        Assert.Contains("e.Handled = typed.Handled;", handler, StringComparison.Ordinal);
    }

    [Fact]
    public void Esc_cancels_the_countdown_after_a_menu_or_sheet_and_before_a_job_or_fullscreen()
    {
        var handler = KeyHandler();
        var rule = handler.IndexOf("e.Key == Key.Escape && _session.AutoNextOffer.Pending && !AnySheetOpen()", StringComparison.Ordinal);
        Assert.True(rule > handler.IndexOf("QuickMenuPopup.IsOpen", StringComparison.Ordinal));
        Assert.True(rule > handler.IndexOf("_session.CancelCapture();", StringComparison.Ordinal));
        Assert.True(rule < handler.IndexOf("ClipSaveTakesEsc()", StringComparison.Ordinal));
        Assert.True(rule < handler.IndexOf("SummaryRunning || DownloadRunning", StringComparison.Ordinal));
        Assert.DoesNotContain("ToggleFullscreen()", handler[..rule], StringComparison.Ordinal);

        // Held down it repeats: one press ends one thing, whatever comes after it.
        var held = handler.IndexOf("if (e.Key == Key.Escape && e.IsRepeat)", StringComparison.Ordinal);
        Assert.InRange(held, 0, handler.IndexOf("if (QuickMenuPopup.IsOpen)", StringComparison.Ordinal));

        var window = XDocument.Parse(Read("src/VideoPlayer.App/MainWindow.xaml"));
        Assert.Equal("취소 (Esc)", (string?)Named(window, "CancelAutoNextButton").Attribute("ToolTip"));
        // Without an outline it was a word on the picture, and only the pointer showed that it is a button.
        Assert.Null(Named(window, "CancelAutoNextButton").Attribute("BorderBrush"));

        // It starts by itself, so a screen reader says it once, with the way out of it; not every second of it.
        Assert.Equal("Assertive", (string?)Named(window, "NextCtaButton").Attribute("AutomationProperties.LiveSetting"));
        Assert.StartsWith($"{AutoNextOffer.CancelWindow.TotalSeconds:0}초 뒤 다음 화", UiCopy.NextEpisodeSoon);
        Assert.StartsWith($"{AutoNextOffer.CancelWindow.TotalSeconds:0}초 뒤 다음 영상", UiCopy.NextVideoSoon);
        Assert.Contains("CancelAutoNextButton.IsVisibleChanged += (_, _) => announce();", Read("src/VideoPlayer.App/MainWindow.Announce.cs"), StringComparison.Ordinal);
    }

    [Fact]
    public void Held_down_a_switch_works_once_and_a_step_goes_on()
    {
        var handler = KeyHandler();
        Assert.Contains("if (e.IsRepeat && ActsOncePerPress(e.Key))", handler, StringComparison.Ordinal);
        var once = Read("src/VideoPlayer.App/MainWindow.xaml.cs").Split('\n').Single(static line => line.Contains("=> key is Key.Space", StringComparison.Ordinal));
        Assert.All(new[] { "Space", "Enter", "F11", "M", "T", "P", "L", "V", "I", "O", "R" }, key => Assert.Contains($"Key.{key}", once, StringComparison.Ordinal));
        Assert.All(new[] { "Left", "Right", "Up", "Down", "Oem" }, key => Assert.DoesNotContain($"Key.{key}", once, StringComparison.Ordinal));
    }

    // Answers: does a focused button stay pressed once while Enter or Space is held, also in the quick menu, and do the steppers go on?
    [Fact]
    public void Held_down_on_a_focused_button_only_a_stepper_repeats()
    {
        var handler = KeyHandler();
        var held = handler.IndexOf("if (e.IsRepeat && e.Key is Key.Enter or Key.Space", StringComparison.Ordinal);
        Assert.InRange(held, 0, handler.IndexOf("if (QuickMenuPopup.IsOpen)", StringComparison.Ordinal));
        Assert.Contains("!RepeatOnHold.IsAttached(pressedButton)", handler, StringComparison.Ordinal);
        Assert.Contains("button.SetValue(AttachedProperty, true);", Read("src/VideoPlayer.App/RepeatOnHold.cs"), StringComparison.Ordinal);
    }

    // Answers: can the list be emptied when all there is to take away is the resume offer, and is the menu built again when that changes?
    [Fact]
    public void The_recent_list_can_be_emptied_while_a_resume_is_offered()
    {
        Assert.True(VideoPlayer.Core.Library.RecentFilesMenu.CanClear(0, resumeOffered: true));
        Assert.True(VideoPlayer.Core.Library.RecentFilesMenu.CanClear(1, resumeOffered: false));
        Assert.False(VideoPlayer.Core.Library.RecentFilesMenu.CanClear(0, resumeOffered: false));

        var menu = Read("src/VideoPlayer.App/RecentFilesMenu.cs");
        Assert.Contains("var resumeOffered = _session.Resume.Continue is not null;", menu, StringComparison.Ordinal);
        Assert.Contains("Prepend(resumeOffered ?", menu, StringComparison.Ordinal);
        Assert.Contains("IsEnabled = RecentFilesMenu.CanClear(entries.Count, resumeOffered),", menu, StringComparison.Ordinal);
    }

    // Answers: with the keyboard in a sheet, do up and down go through its rows instead of changing the volume?
    [Fact]
    public void Up_and_down_in_a_sheet_go_from_row_to_row()
    {
        Assert.Contains("if (e.Key is Key.Up or Key.Down && Keyboard.Modifiers == ModifierKeys.None && OpenSheet() is { IsKeyboardFocusWithin: true })", KeyHandler(), StringComparison.Ordinal);
        var window = XDocument.Parse(Read("src/VideoPlayer.App/MainWindow.xaml"));
        foreach (var layer in new[] { "OverlayTopRightLayer", "OverlayRightLayer", "OverlayCenterLayer" })
        {
            Assert.Equal("Cycle", (string?)Named(window, layer).Attribute("KeyboardNavigation.DirectionalNavigation"));
        }
    }

    [Fact]
    public void Esc_on_the_folder_page_goes_back_to_the_video_and_fullscreen_stays()
    {
        var code = Read("src/VideoPlayer.App/MainWindow.xaml.cs");
        var page = code.IndexOf("case Key.Escape when SeriesPage.IsVisible:", StringComparison.Ordinal);
        Assert.InRange(page, 1, code.IndexOf("case Key.Escape when _fullscreen:", StringComparison.Ordinal));
        Assert.StartsWith("ShowMainPage();\n                FocusStage();", code[page..].Split(":\n", 2)[1].TrimStart(), StringComparison.Ordinal);
    }

    // Answers: after a message or another program, is the keyboard back in the playlist or the sheet it was in? The tour does it with a real dialog.
    [Fact]
    public void The_keyboard_comes_back_to_the_popup_it_was_in_after_the_popup_is_open_again()
    {
        var activated = Read("src/VideoPlayer.App/MainWindow.FloatingChrome.cs").Split('\n').Single(static line => line.Contains("Activated += ", StringComparison.Ordinal) && line.Contains("TakeKeyboardBack", StringComparison.Ordinal));
        foreach (var opens in new[] { "ApplyChromeVisibility();", "UpdateOverlayPopup();", "ApplySidebar();" })
        {
            Assert.InRange(activated.IndexOf(opens, StringComparison.Ordinal), 0, activated.IndexOf("TakeKeyboardBack();", StringComparison.Ordinal));
        }

        // The place is read while the popups are still open: afterwards the keyboard may already be on the window.
        var deactivated = Read("src/VideoPlayer.App/MainWindow.FloatingChrome.cs").Split('\n').Single(static line => line.Contains("Deactivated += ", StringComparison.Ordinal) && line.Contains("KeepKeyboardPlace", StringComparison.Ordinal));
        foreach (var closes in new[] { "ApplyChromeVisibility();", "UpdateOverlayPopup();" })
        {
            Assert.InRange(deactivated.IndexOf("KeepKeyboardPlace();", StringComparison.Ordinal), 0, deactivated.IndexOf(closes, StringComparison.Ordinal));
        }
    }

    [Fact]
    public void Tab_visits_the_buttons_of_the_notices_before_the_floating_chrome_and_also_with_the_docked_bar()
    {
        var chrome = Read("src/VideoPlayer.App/MainWindow.FloatingChrome.cs");
        var stops = Method(chrome, "FloatingChromeStops()");
        var next = stops.IndexOf("CollectTabStops(OverlayBottomRightLayer, stops);", StringComparison.Ordinal);
        var folder = stops.IndexOf("CollectTabStops(OverlayTopLayer, stops);", StringComparison.Ordinal);
        Assert.True(next > 0 && next < folder && folder < stops.IndexOf("CollectTabStops(CaptionBar, stops);", StringComparison.Ordinal));

        Assert.Contains("CollectTabStops(PlayerRoot, stops);", Method(chrome, "TabThroughFloatingChrome(bool backwards"), StringComparison.Ordinal);
        // Esc on one of these buttons gives the keyboard back to the window, as it does in the controller.
        Assert.Contains("OverlayBottomRightLayer.IsKeyboardFocusWithin || OverlayTopLayer.IsKeyboardFocusWithin", Method(chrome, "private bool FloatingChromeHasKeyboardFocus()"), StringComparison.Ordinal);
        // With the keyboard on a notice, Tab still goes into a sheet that opens.
        Assert.Contains("|| sheet.IsKeyboardFocusWithin)", Read("src/VideoPlayer.App/MainWindow.Overlay.cs"), StringComparison.Ordinal);
    }

    [Fact]
    public void A_notice_waits_for_the_keyboard_and_for_somebody_who_can_see_it()
    {
        var expire = Method(Read("src/VideoPlayer.App/MainWindow.Capture.cs"), "void ExpireSeenBanners()");
        Assert.Contains("!CaptureBanner.IsKeyboardFocusWithin", expire, StringComparison.Ordinal);
        Assert.Contains("!ClipBanner.IsKeyboardFocusWithin", expire, StringComparison.Ordinal);
        Assert.Contains("NoticeText.ReadingSeconds(capture.Text)", expire, StringComparison.Ordinal);
        Assert.Contains("NoticeText.ReadingSeconds(clip.Text)", expire, StringComparison.Ordinal);
        var hidden = expire.IndexOf("if (!OverlayTopPopup.IsOpen)", StringComparison.Ordinal);
        Assert.True(hidden > 0 && hidden < expire.IndexOf("_session.DismissCaptureBanner();", StringComparison.Ordinal));

        var tick = Method(Read("src/VideoPlayer.App/MainWindow.xaml.cs"), "void OnTick()");
        var hold = tick.IndexOf("_session.Shell.Status.Hold(", StringComparison.Ordinal);
        Assert.True(hold > tick.IndexOf("if (!OverlayTopLeftPopup.IsOpen)", StringComparison.Ordinal));
        Assert.True(hold < tick.IndexOf("_session.Tick(", StringComparison.Ordinal));
    }

    [Fact]
    public void A_playlist_opened_by_keyboard_takes_the_keyboard_into_its_list()
    {
        var toggle = Method(Read("src/VideoPlayer.App/MainWindow.xaml.cs"), "void ToggleSidebar_Click(");
        Assert.Contains("MostRecentInputDevice is MouseDevice : _mouseDrivenChromeClick", toggle, StringComparison.Ordinal);
        Assert.Contains("OpenSidebarWithFocus();", toggle, StringComparison.Ordinal);
        Assert.Contains("CloseSidebarToStage();", toggle, StringComparison.Ordinal);
    }

    [Fact]
    public void A_gauge_tells_a_screen_reader_the_text_beside_it_and_the_speed_badge_its_speed()
    {
        Assert.Contains("OnCreateAutomationPeer() => new GaugeSliderAutomationPeer(this)", Read("src/VideoPlayer.App/GaugeSlider.cs"), StringComparison.Ordinal);
        var peer = Read("src/VideoPlayer.App/GaugeSliderAutomationPeer.cs");
        Assert.Contains("string IValueProvider.Value => AutomationProperties.GetItemStatus(Gauge);", peer, StringComparison.Ordinal);
        // WPF reports every change of the number for a peer of this family, four times a second while a video plays.
        Assert.DoesNotContain(": SliderAutomationPeer(", peer, StringComparison.Ordinal);
        Assert.DoesNotContain(": RangeBaseAutomationPeer(", peer, StringComparison.Ordinal);

        var badge = Named(XDocument.Parse(Read("src/VideoPlayer.App/MainWindow.xaml")), "SpeedBadge");
        Assert.Contains("StringFormat=재생 속도 {0}", badge.Attribute("AutomationProperties.Name")!.Value, StringComparison.Ordinal);
    }

    // A Windows checkout may end its lines with CR LF.
    private static string Read(string path) => RepoSources.Read(path).Replace("\r\n", "\n");

    private static string KeyHandler()
    {
        var code = Read("src/VideoPlayer.App/MainWindow.xaml.cs");
        var handler = code[code.IndexOf("private void OnPreviewKeyDown", StringComparison.Ordinal)..];
        return handler[..handler.IndexOf("switch (e.Key)", StringComparison.Ordinal)];
    }

    // From the signature to the brace that closes a member of the class.
    private static string Method(string code, string signature)
    {
        var body = code[code.IndexOf(signature, StringComparison.Ordinal)..];
        return body[..body.IndexOf("\n    }", StringComparison.Ordinal)];
    }

    private static XElement Named(XDocument xaml, string name)
        => Assert.Single(xaml.Descendants(), element => element.Attributes().Any(attribute => attribute.Name.LocalName == "Name" && attribute.Value == name));
}
