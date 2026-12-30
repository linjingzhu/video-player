using System.Text.RegularExpressions;
using System.Xml.Linq;
using VideoPlayer.Core.Playback;
using VideoPlayer.Core.Shell;

namespace VideoPlayer.Tests;

// Answers: which rules decide that a click on the picture plays or pauses, that the pointer hides, what the seek bar says under the pointer
// and how far a key moves a gauge? Whether Windows really sends those clicks and moves is checked in the running app (ScreenProbe,
// "pointer and picture").
public class PointerAndPictureTests
{
    private static readonly XNamespace Wpf = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml";
    private static readonly DateTimeOffset Moved = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private static string Chrome => RepoSources.Read("src/VideoPlayer.App/MainWindow.FloatingChrome.cs");
    private static string SeekBar => RepoSources.Read("src/VideoPlayer.App/MainWindow.ChapterMarks.cs");
    private static string Main => RepoSources.Read("src/VideoPlayer.App/MainWindow.xaml.cs");

    [Theory]
    [InlineData(true, true, true, false, 3, true)]
    [InlineData(true, true, true, false, 2.9, false)]
    [InlineData(false, true, true, false, 60, false)] // paused, or at the end
    [InlineData(true, false, true, false, 60, false)] // on the bar, on a notice, on another program's window
    [InlineData(true, true, false, false, 60, false)] // another window is active
    [InlineData(true, true, true, true, 60, false)] // a menu or a sheet is open
    public void The_pointer_leaves_only_a_playing_picture_it_rests_on(bool playing, bool overPicture, bool active, bool menuOrSheet, double idleSeconds, bool hides)
        => Assert.Equal(hides, FullscreenChromeController.ShouldHidePointer(playing, overPicture, active, menuOrSheet, Moved.AddSeconds(idleSeconds), Moved));

    [Fact]
    public void The_pointer_is_hidden_and_shown_in_one_place_and_comes_back_with_the_move_itself()
    {
        var app = Directory.GetFiles(RepoSources.AppDirectory(), "*.cs").Select(File.ReadAllText).ToArray();
        Assert.Equal(1, app.Sum(code => Regex.Count(code, @"Cursor\.Hide\(\)")));
        Assert.Equal(1, app.Sum(code => Regex.Count(code, @"Cursor\.Show\(\)")));
        Assert.Matches(@"_engine\.Host\.MouseMove \+= \(_, e\) =>\s*\{\s*FollowPointer\(\);", Chrome);
        Assert.Matches(@"_closing = true;\s*DropPictureClick\(\);\s*SetPointerHidden\(false\);", Main);
    }

    [Theory]
    [InlineData(0, 500)]
    [InlineData(120, 380)]
    [InlineData(500, 0)]
    [InlineData(2000, 0)] // held down that long, no second press can make it a double click
    public void A_click_waits_for_the_rest_of_the_double_click_time(int heldMs, int waitMs)
        => Assert.Equal(TimeSpan.FromMilliseconds(waitMs), FullscreenChromeController.ClickWait(TimeSpan.FromMilliseconds(500), TimeSpan.FromMilliseconds(heldMs)));

    [Fact]
    public void A_double_click_a_drag_and_a_press_with_other_work_are_no_click_on_the_picture()
    {
        var stage = Slice(Chrome, "private void InitStageDrag()", "private void ApplyStageEdgeInset()");
        Assert.Contains("_pictureClick.Tick += (_, _) => PlayPauseFromPicture();", stage, StringComparison.Ordinal);
        Assert.Matches(@"if \(e\.Clicks == 1\)\s*\{\s*BeginPictureClick\(\);\s*\}\s*else\s*\{\s*DropPictureClick\(\);", stage);
        Assert.Matches(@"if \(CloseSheetFromPictureClick\(\)\)\s*\{\s*DropPictureClick\(\);", stage);
        // The native panel and the strip of the window around it: both end a click and both let a drag cancel it.
        Assert.Equal(2, Regex.Count(stage, @"FinishPictureClick\(\);"));
        Assert.Equal(2, Regex.Count(stage, @"DropPictureClick\(\);\s*if \(CanDragWindow\)"));

        Assert.Contains("_pressHasOtherWork = !IsActive || SharedMenusAreOpen || QuickMenuIsUp;", Chrome, StringComparison.Ordinal);
        Assert.Matches(@"if \(!_pressHasOtherWork\)\s*\{\s*_picturePressedAt = ", Chrome);
        // Only the click that waited long enough may play or pause; the press itself must not.
        Assert.DoesNotContain("_session.PlayPause();", Slice(Main, "private void Video_Click", "private void PlayPauseFromPicture()"), StringComparison.Ordinal);
    }

    [Fact]
    public void The_seek_bar_says_the_time_under_the_real_pointer_and_the_target_of_a_drag()
    {
        Assert.Equal("00:16:16 / 00:40:40", new TransportState { Position = 5, Duration = 2440 }.ReadoutAt(976));

        // Inside a popup IsMouseOver can stay false under a pointer that rests, and a video without chapters has a time as well.
        Assert.Contains("PointerIsOn(SeekHost, cursor)", SeekBar, StringComparison.Ordinal);
        Assert.DoesNotContain("IsMouseOver", SeekBar, StringComparison.Ordinal);
        Assert.DoesNotContain("Chapters.Count == 0", SeekBar, StringComparison.Ordinal);
        Assert.Contains("Placement = PlacementMode.Custom", SeekBar, StringComparison.Ordinal);

        // On every step of the drag, and the tick must not put the old time back.
        Assert.Matches(@"if \(SeekSlider is \{ IsPointerDragging: true \}\)\s*\{\s*OverlayTime\.Text = TimeOnTheBar\(\);\s*UpdateSeekHint\(\);", SeekBar);
        Assert.Contains("OverlayTime.Text = TimeOnTheBar();", Main, StringComparison.Ordinal);
    }

    [Fact]
    public void A_key_on_a_focused_gauge_goes_a_useful_step_and_the_window_leaves_it_alone()
    {
        var volume = Named("VolumeSlider");
        Assert.Equal("0.05", (string?)volume.Attribute("SmallChange"));
        Assert.Equal("0.1", (string?)volume.Attribute("LargeChange"));
        Assert.Equal("60", (string?)Named("SeekSlider").Attribute("LargeChange"));
        Assert.Contains("SeekSlider.SmallChange = _session.JumpSeconds;", SeekBar, StringComparison.Ordinal);

        Assert.Matches(
            @"Keyboard\.FocusedElement is GaugeSlider && e\.Key is Key\.Left or Key\.Right or Key\.Up or Key\.Down\s+or Key\.Home or Key\.End or Key\.PageUp or Key\.PageDown\)\s*\{\s*return;",
            Slice(Main, "private void OnPreviewKeyDown", "switch (e.Key)"));
    }

    [Fact]
    public void The_volume_gauge_is_hit_on_the_whole_row_and_still_drawn_as_a_thin_line()
    {
        var app = XDocument.Parse(RepoSources.Read("src/VideoPlayer.App/App.xaml"));
        var style = Assert.Single(app.Descendants(Wpf + "Style"), e => (string?)e.Attribute(Xaml + "Key") == "SeriesOnVolumeSlider");
        Assert.Equal("28", (string?)style.Descendants(Wpf + "Grid").First().Attribute("MinHeight"));
        Assert.Equal("28", (string?)Assert.Single(style.Descendants(Wpf + "Thumb")).Attribute("Height"));
        Assert.Equal(["2", "2", "28"], style.Descendants(Wpf + "Border").Select(e => (string?)e.Attribute("Height"))); // rest, filled part, what is hit
    }

    [Fact]
    public void A_new_level_is_said_over_the_picture_where_the_bar_has_no_number()
    {
        using var workspace = new TempWorkspace();
        var session = new PlaybackSession(new FakeMediaEngine(), workspace.Data);
        session.SetVolume(0.40);
        session.NudgeVolumeFromWheel(0.05);
        Assert.Equal("", session.Shell.OverlaySkip);

        session.SetVolume(0.40, showOsd: true);
        Assert.Equal(StageVolume.Osd(0.40), session.Shell.OverlaySkip);
        session.NudgeVolumeFromWheel(-0.05, showOsd: true);
        Assert.Equal(StageVolume.Osd(0.35), session.Shell.OverlaySkip);

        Assert.Contains("_session.SetVolume(e.NewValue, showOsd: _compactTransport);", Main, StringComparison.Ordinal);
        Assert.Contains("_session.NudgeVolumeFromWheel(e.Delta > 0 ? 0.05 : -0.05, showOsd: _compactTransport);", Main, StringComparison.Ordinal);
    }

    private static XElement Named(string name)
        => XDocument.Parse(RepoSources.Read("src/VideoPlayer.App/MainWindow.xaml")).Descendants().Single(e => (string?)e.Attribute(Xaml + "Name") == name);

    private static string Slice(string code, string from, string to)
    {
        var start = code.IndexOf(from, StringComparison.Ordinal);
        Assert.True(start >= 0, from);
        var end = code.IndexOf(to, start, StringComparison.Ordinal);
        Assert.True(end > start, to);
        return code[start..end];
    }
}
