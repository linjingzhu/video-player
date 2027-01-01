using VideoPlayer.Core.Shell;

namespace VideoPlayer.Tests;

public class UiScaleTests
{
    private static string Read(string path) => RepoSources.Read(path);

    [Fact]
    public void The_chrome_is_drawn_at_its_design_size_and_one_constant_can_scale_it()
    {
        Assert.Equal(1.0, SeriesOn.UiScale);
        Assert.Equal(1.25, SeriesOn.ChromePixelsFor(1.0));
        Assert.Equal(1.25, SeriesOn.ChromePixelsFor(1.25));
        Assert.Equal(1.5, SeriesOn.ChromePixelsFor(1.5));
        Assert.Equal(1.5, SeriesOn.ChromePixelsFor(1.75));
        Assert.Contains("private double Ui => SeriesOn.UiScale * SeriesOn.ChromePixelsFor(_monitorScale) / _monitorScale;", Read("src/VideoPlayer.App/MainWindow.UiScale.cs"), StringComparison.Ordinal);
    }

    [Fact]
    public void Every_chrome_panel_and_overlay_layer_is_scaled_and_the_video_host_is_not()
    {
        var code = Read("src/VideoPlayer.App/MainWindow.UiScale.cs");
        foreach (var panel in new[] { "CaptionBar", "TransportBar", "OverlayTopLeftLayer", "QuickMenuPanelControl", "SidebarPanel", "OverlayTopLayer", "OverlayCenterLayer" })
        {
            Assert.Contains(panel, code, StringComparison.Ordinal);
        }

        Assert.DoesNotContain("PlayerHost", code, StringComparison.Ordinal);
        Assert.DoesNotContain("VideoHostBorder", code, StringComparison.Ordinal);
    }

    [Fact]
    public void Quick_menu_is_centred_under_the_top_edge_and_has_no_label_in_the_header()
    {
        var menu = Read("src/VideoPlayer.App/MainWindow.QuickMenu.cs");
        Assert.Contains("QuickMenuPopup.HorizontalOffset = Math.Max(0, (PlayerRoot.ActualWidth - rendered) / 2);", menu, StringComparison.Ordinal);

        var xaml = Read("src/VideoPlayer.App/MainWindow.xaml");
        var button = xaml[xaml.IndexOf("x:Name=\"QuickMenuButton\"", StringComparison.Ordinal)..];
        button = button[..button.IndexOf("</Button>", StringComparison.Ordinal)];
        Assert.DoesNotContain("<TextBlock", button, StringComparison.Ordinal);
        Assert.Contains("AutomationProperties.Name=\"퀵메뉴\"", button, StringComparison.Ordinal);
    }

    [Fact]
    public void The_playlist_panel_has_no_outline()
    {
        var xaml = Read("src/VideoPlayer.App/MainWindow.xaml");
        var panel = xaml[xaml.IndexOf("x:Name=\"SidebarPanel\"", StringComparison.Ordinal)..];
        panel = panel[..panel.IndexOf('>', StringComparison.Ordinal)];
        Assert.Contains("BorderThickness=\"0\"", panel, StringComparison.Ordinal);
        Assert.DoesNotContain("BorderBrush", panel, StringComparison.Ordinal);
    }

    [Fact]
    public void The_address_button_sits_left_of_open_file_in_the_controller_and_opens_the_address_dialog()
    {
        var xaml = Read("src/VideoPlayer.App/MainWindow.xaml");
        var link = xaml.IndexOf("x:Name=\"OpenUrlButton\"", StringComparison.Ordinal);
        var open = xaml.IndexOf("Click=\"OpenFile_Click\" ToolTip=\"파일 열기 (Ctrl+O)\"", StringComparison.Ordinal);
        Assert.True(link > 0 && link < open, "the address button must come before the open-file button");
        Assert.Contains("Click=\"OpenUrl_Click\"", xaml[link..open], StringComparison.Ordinal);
        Assert.Contains("Brand.YouTube", xaml[link..open], StringComparison.Ordinal);
        // The floating controller hides every FullOnly item; the address button must stay in it.
        Assert.DoesNotContain("Tag=\"FullOnly\"", xaml[(link - 40)..link], StringComparison.Ordinal);
    }

    [Fact]
    public void A_menu_opened_from_the_view_button_keeps_focus_and_the_floating_controller()
    {
        var focus = Read("src/VideoPlayer.App/MainWindow.Focus.cs");
        Assert.Contains("if (!IsActive || QuickMenuPopup.IsOpen || SharedMenusAreOpen)", focus, StringComparison.Ordinal);

        var chrome = Read("src/VideoPlayer.App/MainWindow.FloatingChrome.cs");
        Assert.Contains("FullscreenTransportPopup.IsOpen = overPicture && show && (IsActive || SharedMenusAreOpen);", chrome, StringComparison.Ordinal);
    }
}

public class GlassCornerTests
{
    private static string Read(string path) => RepoSources.Read(path);

    [Fact]
    public void The_glass_window_is_rounded_by_the_window_manager_so_no_tinted_corner_shows_outside_the_edge()
    {
        var glass = Read("src/VideoPlayer.App/MainWindow.Glass.cs");
        Assert.Contains("DwmSetWindowAttribute(hwnd, DwmWindowCornerPreference, ref round, sizeof(int))", glass, StringComparison.Ordinal);
        Assert.Contains("private double PanelRadius => DwmCornerRadiusDip / Ui;", glass, StringComparison.Ordinal);
    }

    [Fact]
    public void The_floating_panels_are_drawn_with_the_radius_the_window_is_rounded_by()
    {
        var chrome = Read("src/VideoPlayer.App/MainWindow.FloatingChrome.cs");
        Assert.Contains("TransportBar.CornerRadius = new CornerRadius(floating ? PanelRadius : 0);", chrome, StringComparison.Ordinal);
        // The title bar spans the window, so it has square corners; only the controller is a rounded panel.
        Assert.DoesNotContain("CaptionBar.CornerRadius = new CornerRadius(PanelRadius);", chrome, StringComparison.Ordinal);
    }
}

public class TitleHoverTests
{
    private static string Chrome => RepoSources.Read("src/VideoPlayer.App/MainWindow.FloatingChrome.cs");

    [Fact]
    public void The_title_bar_comes_up_while_the_pointer_is_in_a_strip_at_the_top_of_the_window()
    {
        Assert.Contains("private double TitleHoverZone => CaptionHeight * Ui + FloatingGap;", Chrome, StringComparison.Ordinal);
        Assert.Contains("_pointerInTopZone = inside && local.Y <= TitleHoverZone;", Chrome, StringComparison.Ordinal);
        Assert.Contains("CaptionPopup.IsOpen = (IsActive || SharedMenusAreOpen) && ((show && shell.IsPaused) || _pointerInTopZone || (show && CaptionShownByClick) || QuickMenuIsUp);", Chrome, StringComparison.Ordinal);
    }

    [Fact]
    public void The_hover_flag_is_cleared_when_the_pointer_is_not_over_this_window()
    {
        var start = Chrome.IndexOf("private void TrackPointerActivity()", StringComparison.Ordinal);
        var body = Chrome[start..Chrome.IndexOf("private void ApplyChromeVisibility()", StringComparison.Ordinal)];
        Assert.True(body.IndexOf("_pointerInTopZone = false;", StringComparison.Ordinal) < body.IndexOf("!CursorOverThisApp(cursor)", StringComparison.Ordinal));
    }
}
