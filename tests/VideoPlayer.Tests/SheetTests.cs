using System.Globalization;
using System.Xml.Linq;
using VideoPlayer.Core.Capture;
using VideoPlayer.Core.Clip;
using VideoPlayer.Core.Playback;
using VideoPlayer.Core.Shell;

namespace VideoPlayer.Tests;

// Answers: are 구간 저장, 캡처, 자막, 이동 간격 and the address dialog put together the same way, does one sheet close the other, and are the keys
// and the mouse wired to them? The picture tour (scripts/take-screens.ps1) presses them in the running app; how they look is for people to judge.
public class SheetTests
{
    private static readonly XNamespace Wpf = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static string App(string file) => RepoSources.Read(Path.Combine("src", "VideoPlayer.App", file));

    private static XElement Named(string name)
        => Assert.Single(XDocument.Parse(App("MainWindow.xaml")).Descendants(), element => (string?)element.Attribute(Xaml + "Name") == name);

    private static string Between(string source, string from, string to)
    {
        var start = source.IndexOf(from, StringComparison.Ordinal);
        Assert.True(start >= 0, from);
        var end = source.IndexOf(to, start + from.Length, StringComparison.Ordinal);
        Assert.True(end > start, to);
        return source[start..end];
    }

    [Fact]
    public void Opening_a_sheet_closes_the_one_that_was_open()
    {
        using var workspace = new TempWorkspace();
        var session = new PlaybackSession(new FakeMediaEngine(), workspace.Data);
        session.Open(workspace.File("드라마.mkv", [1]));
        var shell = session.Shell;
        var sheets = new (string Name, Action Open, Func<bool> IsOpen)[]
        {
            ("구간 저장", session.OpenClipSheet, () => shell.Clip.Open),
            ("캡처", session.OpenCaptureSheet, () => shell.Capture.Open),
            ("자막", session.OpenSubtitleSheet, () => shell.Subtitles.Open),
            ("이동 간격", session.OpenJumpSecondsSheet, () => shell.Jump.Open)
        };

        foreach (var first in sheets)
        {
            foreach (var second in sheets)
            {
                first.Open();
                second.Open();
                Assert.Equal(new[] { second.Name }, sheets.Where(sheet => sheet.IsOpen()).Select(sheet => sheet.Name));
            }
        }
    }

    [Fact]
    public void A_sheet_that_may_not_open_leaves_the_open_one_alone()
    {
        using var workspace = new TempWorkspace();
        var session = new PlaybackSession(new FakeMediaEngine(), workspace.Data);
        Assert.True(session.OpenUrl("https://example.com/video.mp4").Success);
        session.OpenJumpSecondsSheet();

        session.OpenClipSheet();

        Assert.False(session.Shell.Clip.Open);
        Assert.True(session.Shell.Jump.Open);
    }

    [Fact]
    public void The_options_say_which_one_is_chosen()
    {
        Assert.Equal("원본 복사 형식, 선택됨", UiCopy.Choice(ClipFormats.SpokenName(ClipFormat.StreamCopy), chosen: true));
        Assert.Equal("정확히 자르기 형식", UiCopy.Choice(ClipFormats.SpokenName(ClipFormat.Exact), chosen: false));
        Assert.Equal("jpg 형식", CaptureFormats.SpokenName(CaptureFormat.Jpg));
        Assert.Equal("간격을 초로", CaptureSheetState.SpokenName(CaptureIntervalUnit.Seconds));
        Assert.Equal("간격을 프레임으로", CaptureSheetState.SpokenName(CaptureIntervalUnit.Frames));

        var clip = new ClipSheetState { Format = ClipFormat.Gif };
        Assert.Equal("왕복 끔", clip.PingPongSpokenName);
        clip.PingPong = true;
        Assert.Equal("왕복 켬", clip.PingPongSpokenName);
        Assert.False(clip.EncodingLockHintVisible);

        // These two formats write the frames as they are: the toggle is off there whatever was chosen before, and the sheet says so.
        foreach (var format in new[] { ClipFormat.StreamCopy, ClipFormat.Exact })
        {
            clip.Format = format;
            Assert.Equal("왕복 끔", clip.PingPongSpokenName);
            Assert.True(clip.EncodingLockHintVisible);
        }
    }

    [Theory]
    [InlineData("CaptureSheet", "시작")]
    [InlineData("JumpSecondsSheet", "확인")]
    [InlineData("ClipSheet", "저장")]
    public void A_sheet_ends_with_its_action_and_then_cancel(string sheet, string action)
        => AssertActionThenCancel(Named(sheet), action);

    [Fact]
    public void The_address_dialog_ends_with_the_same_two_buttons()
        => AssertActionThenCancel(XDocument.Parse(App("OpenUrlDialog.xaml")).Root!, "열기");

    private static void AssertActionThenCancel(XElement sheet, string action)
    {
        var buttons = sheet.Descendants(Wpf + "Button").ToArray();
        var (primary, cancel) = (buttons[^2], buttons[^1]);
        Assert.Equal(action, (string?)primary.Attribute("Content"));
        Assert.Equal("{StaticResource JumpConfirmButton}", (string?)primary.Attribute("Style"));
        Assert.Equal("0,0,8,0", (string?)primary.Attribute("Margin"));
        Assert.Equal("취소", (string?)cancel.Attribute("Content"));
        Assert.Equal("{StaticResource JumpSheetButton}", (string?)cancel.Attribute("Style"));
        Assert.Same(primary.Parent, cancel.Parent);
    }

    // The other way round the first Tab landed on 저장 or 취소 at the bottom, before anything was chosen.
    [Theory]
    [InlineData("CaptureSheet", "CaptureCountMinusButton")]
    [InlineData("JumpSecondsSheet", "JumpSecondsMinusButton")]
    [InlineData("ClipSheet", "ClipMarkStartButton")]
    public void The_first_Tab_lands_on_the_first_setting(string sheet, string first)
        => Assert.Equal(first, (string?)Named(sheet).Descendants(Wpf + "Button").First().Attribute(Xaml + "Name"));

    [Fact]
    public void In_the_subtitle_sheet_Tab_reaches_the_main_subtitle_first_then_the_file_button_and_the_close_button_last()
    {
        var sheet = Named("SubtitleSheet");
        var list = Assert.Single(sheet.Descendants(Wpf + "ScrollViewer"));
        Assert.Equal("Local", (string?)list.Attribute("KeyboardNavigation.TabNavigation"));
        Assert.Equal("0", (string?)list.Attribute("KeyboardNavigation.TabIndex"));
        Assert.Equal("False", (string?)list.Attribute("Focusable"));
        Assert.Equal(
            new[] { "PrimarySubtitleRows", "SecondarySubtitleRows" },
            list.Descendants(Wpf + "StackPanel").Select(rows => (string?)rows.Attribute(Xaml + "Name")).OfType<string>());

        var open = Assert.Single(sheet.Descendants(Wpf + "Button"), button => (string?)button.Attribute(Xaml + "Name") == "OpenSubtitleFileButton");
        Assert.Equal("1", (string?)open.Attribute("TabIndex"));

        var close = Assert.Single(sheet.Descendants(Wpf + "Button"), button => button != open);
        Assert.Equal("SubtitlesClose_Click", (string?)close.Attribute("Click"));
        Assert.Equal("닫기 (Esc)", (string?)close.Attribute("ToolTip"));
        Assert.Equal("자막 닫기", (string?)close.Attribute("AutomationProperties.Name"));
        Assert.Null(close.Attribute("KeyboardNavigation.TabIndex") ?? close.Attribute("TabIndex"));
        // Its style gives an icon no colour: without one of its own it is black on the dark panel.
        Assert.Equal("{StaticResource PackTextBrush}", (string?)Assert.Single(close.Elements()).Attribute("Foreground"));
    }

    [Theory]
    [InlineData("CaptureSheet")]
    [InlineData("SubtitleSheet")]
    [InlineData("JumpSecondsSheet")]
    [InlineData("ClipSheet")]
    public void A_sheet_never_takes_the_press_before_its_buttons(string sheet)
        // The subtitle sheet did, with a handler for the press on its way down: every row in it was dead to the mouse.
        => Assert.DoesNotContain(Named(sheet).DescendantsAndSelf().Attributes(), attribute => attribute.Name.LocalName.StartsWith("PreviewMouse", StringComparison.Ordinal));

    [Theory]
    [InlineData("CaptureCountText")]
    [InlineData("CaptureIntervalText")]
    [InlineData("ClipFpsText")]
    [InlineData("JumpSecondsValue")]
    public void A_stepper_value_is_marked_to_be_read_when_it_changes(string value)
        => Assert.Equal("Polite", (string?)Named(value).Attribute("AutomationProperties.LiveSetting"));

    [Fact]
    public void A_subtitle_that_already_shows_in_the_other_place_is_answered_and_changes_nothing()
    {
        var code = RepoSources.MainWindowCode();
        foreach (var (choose, check) in new[]
        {
            ("private void SelectQuickSubtitleFile(", "string.Equals(path, QuickSubtitlePath(!secondary), StringComparison.OrdinalIgnoreCase)"),
            ("private void SelectQuickEmbeddedSubtitle(", "_engine.SelectedSubtitleTrack(!secondary) == id")
        })
        {
            var method = code[code.IndexOf(choose, StringComparison.Ordinal)..];
            var asked = method.IndexOf(check, StringComparison.Ordinal);
            var answered = method.IndexOf("SaySubtitleIsShown(secondary);", StringComparison.Ordinal);
            Assert.True(asked > 0 && asked < answered && answered < method.IndexOf("SetQuickSessionSubtitle(", StringComparison.Ordinal), choose);
        }
    }

    [Theory]
    [InlineData("CaptureSheet")]
    [InlineData("SubtitleSheet")]
    [InlineData("JumpSecondsSheet")]
    [InlineData("ClipSheet")]
    public void Every_sheet_lies_on_the_same_panel_that_lets_no_picture_through(string sheet)
    {
        var brush = Named(sheet).Attribute("Background")!.Value["{StaticResource ".Length..^1];
        var panel = Assert.Single(XDocument.Parse(App("App.xaml")).Descendants(Wpf + "SolidColorBrush"), element => (string?)element.Attribute(Xaml + "Key") == brush);
        Assert.Equal("{StaticResource SkinAPanelColor}", (string?)panel.Attribute("Color"));
    }

    [Theory]
    [InlineData("CaptureSheet", "CaptureSheet")]
    [InlineData("SubtitleSheet", "SubtitleSheet")]
    [InlineData("JumpSecondsOverlay", "JumpSecondsSheet")]
    [InlineData("ClipOverlay", "ClipSheet")]
    public void The_room_around_a_sheet_holds_its_shadow_on_every_side(string outer, string sheet)
    {
        // A popup ends where its content ends: a shadow that reaches further is cut off in a straight line.
        var effect = Named(sheet).Attribute("Effect")!.Value["{StaticResource ".Length..^1];
        var shadow = Assert.Single(XDocument.Parse(App("App.xaml")).Descendants(Wpf + "DropShadowEffect"), element => (string?)element.Attribute(Xaml + "Key") == effect);
        var blur = double.Parse(shadow.Attribute("BlurRadius")!.Value, CultureInfo.InvariantCulture);
        var sides = Named(outer).Attribute("Margin")!.Value.Split(',').Select(side => double.Parse(side, CultureInfo.InvariantCulture));
        Assert.All(sides, side => Assert.InRange(side, blur, double.MaxValue));
    }

    [Fact]
    public void Enter_confirms_the_jump_interval_and_goes_into_the_subtitle_sheet_before_it_means_fullscreen()
    {
        var before = Between(App("MainWindow.xaml.cs"), "private void OnPreviewKeyDown", "switch (e.Key)");
        Assert.Contains("JumpSecondsConfirm_Click(this, new RoutedEventArgs());", before, StringComparison.Ordinal);
        Assert.Contains("_session.Shell.Subtitles.Open && EnterOverlayWithTab(backwards: false)", before, StringComparison.Ordinal);
    }

    [Fact]
    public void Cancel_stops_a_running_clip_save_before_it_closes_the_sheet()
    {
        var clip = App("MainWindow.Clip.cs");
        Assert.Contains("CancelClipSave();", Between(clip, "private void ClipCancel_Click", "_session.CloseClipSheet();"), StringComparison.Ordinal);
        Assert.Contains("ClipSaveButton.IsEnabled = clip.CanSave && !_clipSaving;", clip, StringComparison.Ordinal);
    }

    [Fact]
    public void A_refused_folder_is_said()
    {
        foreach (var (file, setter) in new[] { ("MainWindow.Clip.cs", "SetClipFolder"), ("MainWindow.Capture.cs", "SetCaptureFolder") })
        {
            Assert.Contains($"if (_session.{setter}(dialog.SelectedPath))", App(file), StringComparison.Ordinal);
            Assert.Contains("ReportFailure(UiCopy.FolderRefused);", App(file), StringComparison.Ordinal);
        }
    }

    [Fact]
    public void The_interval_of_a_single_picture_is_off_and_still_says_why()
    {
        Assert.Contains("CaptureIntervalRow.IsEnabled = !intervalIdle;", App("MainWindow.Capture.cs"), StringComparison.Ordinal);
        Assert.Equal("True", (string?)Named("CaptureIntervalRow").Attribute("ToolTipService.ShowOnDisabled"));
    }

    [Fact]
    public void A_long_subtitle_list_scrolls_inside_the_picture()
    {
        // Set before the popup is measured: a popup that changes size after it opened goes on painting its first size.
        var update = Between(App("MainWindow.Overlay.cs"), "private void UpdateOverlayPopup()", "UpdateLayout();");
        Assert.Contains("SubtitleSheet.MaxHeight = ", update, StringComparison.Ordinal);
    }

    [Fact]
    public void The_quick_menu_refreshes_the_subtitle_files_without_opening_the_sheet()
    {
        var quick = App("MainWindow.QuickMenu.cs");
        Assert.Contains("_session.RefreshSubtitleFiles();", quick, StringComparison.Ordinal);
        Assert.DoesNotContain("SubtitleSheet()", quick, StringComparison.Ordinal);
    }
}
