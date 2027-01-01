using System.Xml.Linq;
using VideoPlayer.Core.Shell;

namespace VideoPlayer.Tests;

/// <summary>
/// The floating header and controller are popups placed from the window's size and position. They went stale after a resize
/// and lagged behind a window drag; these contracts keep the hooks that fix that, and the layout of the controller.
/// </summary>
public class FloatingChromeFollowTests
{
    private static readonly XNamespace Wpf = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static string Chrome => RepoSources.Read("src/VideoPlayer.App/MainWindow.FloatingChrome.cs");

    [Fact]
    public void A_resize_places_the_floating_panels_again_at_once()
    {
        // The playlist first: the notices and sheets are placed beside it when it lies over the picture.
        Assert.Contains("SizeChanged += (_, _) => { ApplyChromeVisibility(); ApplySidebar(); UpdateOverlayPopup(); RefreshVideoPanels(); };", Chrome);
    }

    [Fact]
    public void Moving_the_window_moves_every_open_popup_with_it()
    {
        Assert.Contains("LocationChanged += (_, _) => FollowWindowMove();", Chrome);
        var body = Chrome[Chrome.IndexOf("private void FollowWindowMove()", StringComparison.Ordinal)..];
        Assert.Contains("foreach (var popup in DpiFollowPopups())", body);
        Assert.Contains("popup.HorizontalOffset = offset + 1;", body);
        Assert.Contains("popup.HorizontalOffset = offset;", body);
        // The panels over the video are child windows of the player: Windows moves them along, so there is nothing to follow.
        var xaml = RepoSources.Read("src/VideoPlayer.App/MainWindow.xaml");
        Assert.Contains("VideoPanel x:Name=\"FullscreenTransportPopup\"", xaml, StringComparison.Ordinal);
        Assert.Contains("VideoPanel x:Name=\"CaptionPopup\"", xaml, StringComparison.Ordinal);
    }

    [Fact]
    public void The_floating_header_is_a_square_bar_with_no_rounded_corner_or_clip()
    {
        Assert.DoesNotContain("RoundCaptionClip", Chrome);
        Assert.DoesNotContain("new RectangleGeometry(", Chrome);
        Assert.Contains("CaptionCornerRadius => default;", RepoSources.Read("src/VideoPlayer.App/MainWindow.RoundedCorners.cs"));
    }

    [Fact]
    public void The_floating_header_is_a_window_style_bar_across_the_full_width_flush_with_the_top_edge()
    {
        Assert.Contains("CaptionPopup.Width = seen.Width * factor;", Chrome);
        Assert.Contains("CaptionPopup.HorizontalOffset = seen.Left;", Chrome);
        Assert.Contains("CaptionPopup.VerticalOffset = seen.Top;", Chrome);
        // Same look as the docked title bar: its fill and divider, the title centered.
        var floatingBranch = Chrome[Chrome.IndexOf("if (captionFloats)", StringComparison.Ordinal)..Chrome.IndexOf("CaptionBar.Visibility = _fullscreen", StringComparison.Ordinal)];
        Assert.Contains("FindResource(\"SeriesOnChromeBrush\")", floatingBranch);
        Assert.Contains("FindResource(\"SeriesOnDividerBrush\")", floatingBranch);
        Assert.DoesNotContain("FloatingEdgeBrush", floatingBranch);
        Assert.Contains("CaptionTitleHost.HorizontalAlignment = HorizontalAlignment.Center;", floatingBranch);
        Assert.DoesNotContain("captionWidth", Chrome);
    }

    [Fact]
    public void A_click_on_the_picture_in_window_mode_brings_up_the_title_bar_for_the_idle_time()
    {
        Assert.Contains("_captionClickUntil = DateTimeOffset.UtcNow.AddSeconds(SeriesOn.FullscreenIdleHideSeconds);", Chrome);
        Assert.Contains("(show && CaptionShownByClick)", Chrome);
        // Window mode only: fullscreen has no title bar at all, there the click brings the bar.
        var click = Chrome[Chrome.IndexOf("if (_session.Shell.ControlsOverPicture)", StringComparison.Ordinal)..Chrome.IndexOf("_engine.Host.MouseUp", StringComparison.Ordinal)];
        Assert.Matches(@"if \(!_fullscreen\)\s*\{\s*_captionClickUntil", click);
        Assert.Contains("_session.NoteActivity(DateTimeOffset.UtcNow);", click);
    }

    [Fact]
    public void The_seek_gauge_sits_in_its_own_row_with_side_margins_and_is_centered_on_its_track()
    {
        var window = XDocument.Parse(RepoSources.Read("src/VideoPlayer.App/MainWindow.xaml"));
        var bar = Assert.Single(window.Descendants(Wpf + "Border"), e => (string?)e.Attribute(Xaml + "Name") == "TransportBar");
        Assert.Equal(SeriesOn.TransportHeightPx.ToString(), (string?)bar.Attribute("Height"));

        var host = Assert.Single(window.Descendants(Wpf + "Grid"), e => (string?)e.Attribute(Xaml + "Name") == "SeekHost");
        Assert.Equal("Center", (string?)host.Attribute("VerticalAlignment"));
        Assert.NotEqual("0", (string?)host.Attribute("Margin"));

        var app = XDocument.Parse(RepoSources.Read("src/VideoPlayer.App/App.xaml"));
        var style = Assert.Single(app.Descendants(Wpf + "Style"), e => (string?)e.Attribute(Xaml + "Key") == "SeriesOnSeekSlider");
        var tracks = style.Descendants(Wpf + "Border").Where(e => (string?)e.Attribute("Height") == "4").ToArray();
        Assert.Equal(2, tracks.Length); // the resting track and its filled part
        Assert.All(tracks, track => Assert.Equal("Center", (string?)track.Attribute("VerticalAlignment")));
    }

    [Fact]
    public void The_docked_slot_and_the_floating_controller_share_one_height()
    {
        var window = XDocument.Parse(RepoSources.Read("src/VideoPlayer.App/MainWindow.xaml"));
        var slot = Assert.Single(window.Descendants(Wpf + "Border"), e => (string?)e.Attribute(Xaml + "Name") == "TransportDockSlot");
        Assert.Equal(SeriesOn.TransportHeightPx.ToString(), (string?)slot.Attribute("Height"));
    }
}

public class FloatingPanelFillTests
{
    [Fact]
    public void White_icons_stay_readable_over_a_bright_picture()
    {
        var app = RepoSources.Read("src/VideoPlayer.App/App.xaml");
        Assert.Contains("<GradientStop Color=\"#99303036\" Offset=\"0.4\"/>", app); // 60% where the icons begin
        Assert.Contains("<GradientStop Color=\"#A6141418\" Offset=\"1\"/>", app);
        Assert.Contains("floating ? \"SeriesOnGlassTransportBrush\" : \"SeriesOnTransportBrush\"", RepoSources.Read("src/VideoPlayer.App/MainWindow.FloatingChrome.cs"));
        Assert.Contains("<LinearGradientBrush x:Key=\"FloatingEdgeBrush\"", RepoSources.Read("src/VideoPlayer.App/App.xaml"));
    }
}

public class FloatingPlaylistTests
{
    private static string Xaml => RepoSources.Read("src/VideoPlayer.App/MainWindow.xaml");
    private static string Chrome => RepoSources.Read("src/VideoPlayer.App/MainWindow.FloatingChrome.cs");

    [Fact]
    public void The_playlist_is_a_popup_panel_with_the_window_corner_radius_not_a_layout_column()
    {
        Assert.DoesNotContain("SidebarContentColumn", Xaml);
        var start = Xaml.IndexOf("<Popup x:Name=\"SidebarPopup\"", StringComparison.Ordinal);
        var end = Xaml.IndexOf("</Popup>", start, StringComparison.Ordinal);
        Assert.True(start > 0 && end > start);
        var popup = Xaml[start..end];
        Assert.Contains("x:Name=\"SidebarPanel\"", popup);
        Assert.Contains("CornerRadius=\"8\"", popup);
        Assert.Contains("x:Name=\"SidebarList\"", popup);
    }

    [Fact]
    public void The_playlist_header_has_open_file_open_folder_and_close_buttons()
    {
        var start = Xaml.IndexOf("<Popup x:Name=\"SidebarPopup\"", StringComparison.Ordinal);
        var end = Xaml.IndexOf("x:Name=\"PlaylistHeading\"", start, StringComparison.Ordinal);
        var header = Xaml[start..end];
        Assert.Contains("Click=\"OpenFile_Click\"", header);
        Assert.Contains("Click=\"OpenFolder_Click\"", header);
        Assert.Contains("Click=\"ToggleSidebar_Click\"", header);
    }

    [Fact]
    public void The_playlist_sits_right_of_the_window_with_a_gap_and_falls_back_inside_when_the_screen_ends()
    {
        Assert.Contains("SidebarPopup.HorizontalOffset = ActualWidth + SidebarFloatGap;", Chrome);
        Assert.Contains("rightPx + needsPx <= work.Right", Chrome);
        Assert.Contains("SidebarPopup.HorizontalOffset = seen.Left + seen.Width - width - inset;", Chrome);
        Assert.Contains("DpiFollowPopups()", Chrome);
    }
}

public class ChromeScaleTests
{
    // 70% of the earlier chrome, rounded to even DIP values so every edge lands on whole device pixels at 100%, 150% and 200%.
    [Theory]
    [InlineData(SeriesOn.TransportHeightPx, 52)]
    [InlineData(SeriesOn.FloatingTransportWidthPx, 550)]
    [InlineData(SeriesOn.FloatingPlaylistWidthPx, 314)]
    [InlineData(SeriesOn.FullscreenTransportInsetPx, 12)]
    [InlineData(SeriesOn.FullscreenTransportRadiusPx, 8)]
    public void Chrome_sizes_are_seventy_percent_and_even(int actual, int expected)
    {
        Assert.Equal(expected, actual);
        Assert.Equal(0, actual % 2);
    }

    [Fact]
    public void Header_and_icon_button_sizes_in_markup_are_even()
    {
        var app = RepoSources.Read("src/VideoPlayer.App/App.xaml");
        foreach (var size in new[] { "Property=\"Width\" Value=\"30\"", "Property=\"Height\" Value=\"30\"", "Property=\"Width\" Value=\"32\"", "Property=\"Height\" Value=\"24\"" })
        {
            Assert.Contains(size, app);
        }
    }

    [Fact]
    public void Chrome_icons_are_svg_path_geometry_through_MaterialIcon()
    {
        var xaml = RepoSources.Read("src/VideoPlayer.App/MainWindow.xaml");
        Assert.DoesNotContain("<Image", xaml);
        Assert.DoesNotContain("FontFamily=\"Segoe MDL2", xaml);
        Assert.Contains("local:MaterialIcon Data=\"{StaticResource Material.Description}\" Width=\"16\" Height=\"16\"", xaml);
    }
}
