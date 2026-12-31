using VideoPlayer.Core.Shell;

namespace VideoPlayer.Tests;

public class FloatingTransportTests
{
    [Theory]
    [InlineData(1280, 520)]
    [InlineData(3000, 520)]
    [InlineData(544, 520)]
    [InlineData(400, 376)]
    [InlineData(0, 0)]
    public void The_controller_stays_compact(double window, double expected)
        => Assert.Equal(expected, FloatingTransport.Width(window, 1), 3);

    private static readonly ScreenArea Left = new(0, 0, 1920, 1080);
    private static readonly ScreenArea Right = new(1920, 0, 2560, 1440);

    [Theory]
    [InlineData(100, 100, 0, 0, 1280, 800)]       // all on the screen
    [InlineData(-640, 100, 640, 0, 640, 800)]     // half over the left edge
    [InlineData(100, -200, 0, 200, 1280, 600)]    // over the top edge
    [InlineData(100, 680, 0, 0, 1280, 400)]       // over the bottom edge
    [InlineData(-9000, 100, 0, 0, 1280, 800)]     // on no monitor: as a whole
    public void Only_the_part_of_the_picture_on_the_screen_counts(double x, double y, double left, double top, double width, double height)
        => Assert.Equal(new ScreenArea(left, top, width, height),
            FloatingTransport.VisiblePart(new ScreenArea(x, y, 1280, 800), [Left], 1280, 800));

    [Theory]
    [InlineData(1000, 0, 920)]     // most of it on the left monitor
    [InlineData(1600, 320, 960)]   // most of it on the right one
    public void Across_two_monitors_the_one_with_most_of_the_picture_counts(double x, double left, double width)
        => Assert.Equal(new ScreenArea(left, 0, width, 800),
            FloatingTransport.VisiblePart(new ScreenArea(x, 100, 1280, 800), [Left, Right], 1280, 800));

    /// <summary>At 150% a pixel is two thirds of the picture's unit; a monitor left of the main one has negative places.</summary>
    [Fact]
    public void The_part_is_given_in_the_units_of_the_picture()
        => Assert.Equal(new ScreenArea(640, 0, 640, 620),
            FloatingTransport.VisiblePart(new ScreenArea(-2880, 150, 1920, 1200), [new ScreenArea(-1920, 0, 1920, 1080)], 1280, 800));

    /// <summary>In a narrow window the controller reaches the right corner, where 다음 화 and a playlist floating over the picture are.</summary>
    [Fact]
    public void What_sits_in_the_bottom_right_corner_stays_above_the_controller()
    {
        Assert.Equal(64, FloatingTransport.Reach(1));
        var overlay = RepoSources.Read(Path.Combine("src", "VideoPlayer.App", "MainWindow.Overlay.cs"));
        Assert.Contains("area.Height - size.Height - ControlsReach", overlay, StringComparison.Ordinal);
        var chrome = RepoSources.Read(Path.Combine("src", "VideoPlayer.App", "MainWindow.FloatingChrome.cs"));
        Assert.Contains("=> !_transportInPopup ? 0 : _compactTransport ? FloatingTransport.Reach(Ui) : SeriesOn.TransportHeightPx * Ui;", chrome, StringComparison.Ordinal);
        Assert.Contains("seen.Height - ControlsReach", chrome, StringComparison.Ordinal);
        Assert.Contains("PlayerRoot.ActualHeight - top - inset - FloatingTransport.Reach(Ui)", chrome, StringComparison.Ordinal);
    }
}

// Answers: is the repeat toggle on the floating controller, does its shape show the state, and is there room for it?
// The widths are added up from the markup; the real text width needs the running app.
public class FloatingRepeatToggleTests
{
    private static readonly System.Xml.Linq.XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static System.Xml.Linq.XElement Bar()
        => System.Xml.Linq.XDocument.Parse(RepoSources.Read("src/VideoPlayer.App/MainWindow.xaml")).Descendants()
            .Single(e => (string?)e.Attribute(X + "Name") == "TransportBar");

    private static bool Floats(System.Xml.Linq.XElement e)
        => e.AncestorsAndSelf().All(a => (string?)a.Attribute("Tag") != "FullOnly") && (string?)e.Attribute(X + "Name") != "HamburgerButton";

    [Fact]
    public void The_toggle_floats_and_changes_shape()
    {
        var button = Bar().Descendants().Single(e => (string?)e.Attribute(X + "Name") == "LoopPlaybackButton");
        Assert.True(Floats(button));
        Assert.Equal("LoopPlayback_Click", (string?)button.Attribute("Click"));
        Assert.Equal(
            ["{StaticResource Material.Repeat}", "{StaticResource Material.RepeatOn}"],
            button.Descendants().Select(e => (string?)e.Attribute("Data")).OfType<string>());
        var clip = RepoSources.Read("src/VideoPlayer.App/MainWindow.Clip.cs");
        Assert.Contains("LoopOnIcon.Visibility = _session.PlaybackLoopOn ? Visibility.Visible : Visibility.Collapsed;", clip, StringComparison.Ordinal);
        Assert.Contains("LoopOffIcon.Visibility = _session.PlaybackLoopOn ? Visibility.Collapsed : Visibility.Visible;", clip, StringComparison.Ordinal);
    }

    [Fact]
    public void Everything_fits_with_the_speed_and_the_download_button_showing()
    {
        var bar = Bar();
        var buttons = bar.Descendants().Count(e => e.Name.LocalName == "Button" && Floats(e));
        var dividers = bar.Descendants().Count(e => (string?)e.Attribute("Style") == "{StaticResource SeriesOnDivider}" && Floats(e));
        const double text = 96 + 12 + 28 + 6; // "00:00:00 / 00:00:00" and "1.25x" in Segoe UI 11, rounded up, with their margins
        var needed = (buttons * 30) + (dividers * 13) + SeriesOn.FloatingVolumeWidthPx + 4 + text;
        var room = SeriesOn.FloatingTransportWidthPx - 16 - 2; // padding and outline
        Assert.InRange(needed, 1, room);
    }
}

// Answers: which size does the window get for a video, and does a dragged edge keep the picture's shape?
// Whether Windows and mpv really send these sizes in this order needs the running app.
public class WindowFitTests
{
    private const double Frame = 12;

    [Theory]
    [InlineData(1920, 1080, 800, 1412.9, 800)]  // 16:9 at the default height
    [InlineData(1440, 1080, 800, 1062.7, 800)]  // 4:3
    [InlineData(1080, 1920, 800, 544, 957.8)]   // upright: as narrow as the controller allows, taller
    [InlineData(2390, 1000, 1000, 1920, 810.3)] // cinema: the screen is the limit
    [InlineData(1920, 1080, 2000, 1833.3, 1036.5)]
    public void The_window_is_as_wide_as_the_picture(double videoW, double videoH, double height, double width, double expectedHeight)
    {
        var size = WindowFit.Size(videoW / videoH, height, Frame, WindowFit.MinVideoWidth, 600, 1920, 1036.5);
        Assert.Equal(width, size.Width, 1.0);
        Assert.Equal(expectedHeight, size.Height, 1.0);
        Assert.Equal(videoW / videoH, (size.Width - Frame) / (size.Height - Frame), 0.01);
    }

    [Theory]
    [InlineData(4, 1, 1366, 728)]   // too wide for a low screen: the minimum height stays
    [InlineData(1, 4, 1366, 728)]   // too tall for the screen: the minimum width stays
    public void A_shape_the_screen_cannot_hold_stays_inside_it(double videoW, double videoH, double maxW, double maxH)
    {
        var size = WindowFit.Size(videoW / videoH, 800, Frame, WindowFit.MinVideoWidth, 600, maxW, maxH);
        Assert.InRange(size.Width, WindowFit.MinVideoWidth, maxW);
        Assert.InRange(size.Height, 600, maxH);
    }

    [Fact]
    public void Dragging_any_edge_keeps_the_shape_and_the_opposite_edge()
    {
        var rect = new SizingRect(100, 100, 1500, 900);
        foreach (var edge in Enum.GetValues<SizingEdge>())
        {
            var kept = WindowFit.Drag(rect, edge, 16 / 9d, Frame, WindowFit.MinVideoWidth, 600);
            Assert.Equal(16 / 9d, (kept.Width - Frame) / (kept.Height - Frame), 0.01);
            var name = edge.ToString();
            Assert.Equal(name.Contains("Left") ? rect.Right : rect.Left, name.Contains("Left") ? kept.Right : kept.Left);
            Assert.Equal(name.Contains("Top") ? rect.Bottom : rect.Top, name.Contains("Top") ? kept.Bottom : kept.Top);
        }

        var smallest = WindowFit.Drag(new SizingRect(0, 0, 50, 50), SizingEdge.BottomRight, 16 / 9d, Frame, WindowFit.MinVideoWidth, 600);
        Assert.Equal(600, smallest.Height);
    }

    [Theory]
    [InlineData(100, 1280, 1400, 40)]
    [InlineData(10, 1280, 1400, 0)]      // not past the left edge
    [InlineData(700, 1000, 1400, 500)]   // 500 is the middle, and also fits 1920
    [InlineData(900, 1000, 1400, 520)]   // not past the right edge
    public void The_window_grows_around_its_middle_inside_the_screen(double left, double from, double to, double expected)
        => Assert.Equal(expected, WindowFit.Place(left, from, to, 0, 1920));

    [Fact]
    public void The_tick_fits_the_window_and_an_unknown_size_is_not_a_size()
    {
        Assert.Contains("FitWindowToVideo();", RepoSources.Read("src/VideoPlayer.App/MainWindow.xaml.cs"), StringComparison.Ordinal);
        Assert.Contains("known > 0 ? known : 0", RepoSources.Read("src/VideoPlayer.App/Playback/MpvMediaEngine.cs"), StringComparison.Ordinal);
    }
}
