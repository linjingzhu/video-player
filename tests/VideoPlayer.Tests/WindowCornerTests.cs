using VideoPlayer.Core.Shell;

namespace VideoPlayer.Tests;

/// <summary>The player window is rounded like the floating playlist, and its title bar rounds only the top corners.</summary>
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
        Assert.Contains("new CornerRadius(SeriesOn.RadiusWindow, SeriesOn.RadiusWindow, 0, 0)", corners, StringComparison.Ordinal);

        var chrome = ReadRepoFile("src", "VideoPlayer.App", "MainWindow.FloatingChrome.cs");
        Assert.DoesNotContain("CaptionBar.CornerRadius = new CornerRadius(0)", chrome, StringComparison.Ordinal);
        Assert.Equal(2, chrome.Split("CaptionBar.CornerRadius = CaptionCornerRadius;").Length - 1);

        var glass = ReadRepoFile("src", "VideoPlayer.App", "MainWindow.Glass.cs");
        Assert.Contains("if (popup != CaptionPopup)\n        {\n            EnableBlur(", glass.Replace("\r\n", "\n"), StringComparison.Ordinal);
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
