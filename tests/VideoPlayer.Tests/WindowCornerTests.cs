using VideoPlayer.Core.Shell;

namespace VideoPlayer.Tests;

/// <summary>The player window is rounded like the floating playlist, and its title bar is cut round at the top only.</summary>
public class WindowCornerTests
{
    [Fact]
    public void Window_radius_matches_the_playlist_panel()
    {
        var xaml = ReadRepoFile("src", "VideoPlayer.App", "MainWindow.xaml");
        Assert.Contains("x:Name=\"SidebarPanel\"", xaml, StringComparison.Ordinal);
        var panel = xaml[xaml.IndexOf("x:Name=\"SidebarPanel\"", StringComparison.Ordinal)..];
        Assert.Contains($"CornerRadius=\"{SeriesOn.RadiusWindow}\"", panel[..panel.IndexOf('>')], StringComparison.Ordinal);
    }

    [Fact]
    public void Rounding_goes_through_window_chrome_which_owns_the_region()
    {
        // WindowChrome resets the window region on every move and resize; a region of our own would be replaced by a rectangle.
        var corners = ReadRepoFile("src", "VideoPlayer.App", "MainWindow.RoundedCorners.cs");
        Assert.Contains("chrome.CornerRadius = new CornerRadius(SeriesOn.RadiusWindow)", corners, StringComparison.Ordinal);
        Assert.DoesNotContain("SetWindowRgn(hwnd", corners, StringComparison.Ordinal);
    }

    [Fact]
    public void Title_bar_rounds_only_its_top_corners_and_skips_the_acrylic()
    {
        var corners = ReadRepoFile("src", "VideoPlayer.App", "MainWindow.RoundedCorners.cs");
        Assert.Contains("CaptionCornerRadius => default;", corners, StringComparison.Ordinal);
        var region = ReadRepoFile("src", "VideoPlayer.App", "MainWindow.CaptionRegion.cs");
        Assert.Contains("GetWindowRgn(player, region)", region, StringComparison.Ordinal);

        var chrome = ReadRepoFile("src", "VideoPlayer.App", "MainWindow.FloatingChrome.cs");
        Assert.DoesNotContain("CaptionBar.CornerRadius = new CornerRadius(0)", chrome, StringComparison.Ordinal);
        Assert.Equal(2, chrome.Split("CaptionBar.CornerRadius = CaptionCornerRadius;").Length - 1);

        var glass = ReadRepoFile("src", "VideoPlayer.App", "MainWindow.Glass.cs");
        Assert.Contains("var panel = popup == FullscreenTransportPopup && _compactTransport;", glass, StringComparison.Ordinal);
        Assert.Contains("if (panel)\n        {\n            _transportIsGlass = ", glass.Replace("\r\n", "\n"), StringComparison.Ordinal);
        Assert.Equal(2, glass.Split("EnableAcrylic(").Length - 1); // that one call and the method itself
    }

    [Fact]
    public void Moving_to_a_monitor_with_another_scale_places_the_video_and_panels_again()
    {
        // The window's DIP size is the same on a 100% and a 150% monitor, so the video panel (HwndHost) would keep its old pixels.
        var main = ReadRepoFile("src", "VideoPlayer.App", "MainWindow.xaml.cs");
        Assert.Contains("InitDpiFollow();", main, StringComparison.Ordinal);

        var dpi = ReadRepoFile("src", "VideoPlayer.App", "MainWindow.Dpi.cs");
        Assert.Contains("DpiChanged +=", dpi, StringComparison.Ordinal);
        Assert.Contains("VideoHostBorder.Padding = new Thickness(padding.Left, padding.Top, padding.Right + 1, padding.Bottom);", dpi, StringComparison.Ordinal);
        Assert.Contains("popup.IsOpen = false;", dpi, StringComparison.Ordinal);
        foreach (var popup in new[] { "SidebarPopup", "FullscreenTransportPopup", "CaptionPopup" })
        {
            Assert.Contains(popup, dpi, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Floating_panels_follow_the_player_in_the_stacking_order()
    {
        // A WPF popup is a topmost window; left so, the controller stayed above other apps while the player went behind them.
        var topmost = ReadRepoFile("src", "VideoPlayer.App", "MainWindow.Topmost.cs");
        Assert.Contains("captured.Opened += (_, _) => ApplyPopupZOrder(captured);", topmost, StringComparison.Ordinal);
        Assert.Contains("Topmost ? HwndTopmost : HwndNoTopmost", topmost, StringComparison.Ordinal);
        Assert.Contains("Topmost = _session.AlwaysOnTop;", topmost, StringComparison.Ordinal);
        Assert.Contains("InitTopmost();", ReadRepoFile("src", "VideoPlayer.App", "MainWindow.xaml.cs"), StringComparison.Ordinal);
    }

    [Fact]
    public void Always_on_top_is_a_saved_setting_off_by_default()
    {
        Assert.False(VideoPlayer.Core.Library.AppSettings.FromJson(null).AlwaysOnTop);
        var on = VideoPlayer.Core.Library.AppSettings.FromJson("{}");
        on.SetAlwaysOnTop(true);
        Assert.True(VideoPlayer.Core.Library.AppSettings.FromJson(on.ToJson()).AlwaysOnTop);
        Assert.Contains("\"alwaysOnTop\": true", on.ToJson(), StringComparison.Ordinal);
        Assert.Contains("Tag=\"alwaysOnTop\" Header=\"항상 위\" InputGestureText=\"T\" IsCheckable=\"True\"",
            ReadRepoFile("src", "VideoPlayer.App", "MainWindow.xaml"), StringComparison.Ordinal);
    }

    [Fact]
    public void Always_on_top_is_in_the_quick_menu_beside_fullscreen()
    {
        var quick = ReadRepoFile("src", "VideoPlayer.App", "MainWindow.QuickMenu.cs");
        var fullscreen = quick.IndexOf("QuickChoice(\"전체화면\"", StringComparison.Ordinal);
        var onTop = quick.IndexOf("QuickChoice(UiCopy.AlwaysOnTopMenu, ToggleAlwaysOnTop, _session.AlwaysOnTop, \"T\")", StringComparison.Ordinal);
        Assert.True(fullscreen > 0 && onTop > fullscreen);
    }

    [Fact]
    public void Folder_and_save_dialogs_are_owned_by_the_player()
    {
        // With 항상 위 an unowned dialog could open behind the player.
        foreach (var file in new[] { "MainWindow.Capture.cs", "MainWindow.Clip.cs", "MainWindow.Download.cs", "MainWindow.xaml.cs" })
        {
            var code = ReadRepoFile("src", "VideoPlayer.App", file);
            Assert.DoesNotContain("dialog.ShowDialog() == System.Windows.Forms", code, StringComparison.Ordinal);
            Assert.DoesNotContain("dialog.ShowDialog() != System.Windows.Forms", code, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Playlist_row_tooltip_does_not_cover_the_next_row_on_keyboard_focus()
    {
        var main = ReadRepoFile("src", "VideoPlayer.App", "MainWindow.xaml.cs");
        Assert.Contains("ToolTipService.SetShowsToolTipOnKeyboardFocus(item, false)", main, StringComparison.Ordinal);
    }

    [Fact]
    public void Always_on_top_lives_only_in_settings_not_in_window_json()
    {
        // An old window.json with "alwaysOnTop" still loads; the key is no longer written there.
        var memory = VideoPlayer.Core.Library.WindowMemory.FromJson("{\"alwaysOnTop\": true, \"fitMode\": \"cover\"}");
        Assert.DoesNotContain("alwaysOnTop", memory.ToJson(), StringComparison.OrdinalIgnoreCase);
        Assert.Equal(VideoPlayer.Core.Playback.FitModes.Cover, memory.FitMode);
    }

    [Fact]
    public void Scale_follow_reacts_only_to_the_windows_own_change_and_gives_focus_back()
    {
        // Image raises the same bubbling DpiChanged event; reopening every panel for each thumbnail would flicker and drop focus.
        var dpi = ReadRepoFile("src", "VideoPlayer.App", "MainWindow.Dpi.cs");
        Assert.Contains("ReferenceEquals(e.OriginalSource, this)", dpi, StringComparison.Ordinal);
        Assert.Contains("focusWasInPopup |= popup.Child is { IsKeyboardFocusWithin: true }", dpi, StringComparison.Ordinal);
        Assert.Contains("FocusAgain(focused);", dpi, StringComparison.Ordinal);
    }

    private static string ReadRepoFile(params string[] parts)
    {
        var relative = Path.Combine(parts);
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, relative);
            if (File.Exists(candidate))
            {
                return File.ReadAllText(candidate);
            }
        }

        throw new FileNotFoundException(relative);
    }
}
