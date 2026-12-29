namespace VideoPlayer.Tests;

// Answers: is the inset of a maximized window wired, and does fullscreen give a maximized window back? Source text only; the picture
// tour maximizes the real window and measures where its ✕ and the playlist are.
public class MaximizedWindowTests
{
    [Fact]
    public void A_maximized_window_keeps_its_content_on_the_screen_and_fullscreen_has_no_inset()
    {
        var code = RepoSources.Read(Path.Combine("src", "VideoPlayer.App", "MainWindow.Maximized.cs"));
        Assert.Contains("WindowState == WindowState.Maximized && WindowStyle != WindowStyle.None", code, StringComparison.Ordinal);
        Assert.Contains("PlayerRoot.Margin = inset;", code, StringComparison.Ordinal);
        var chrome = RepoSources.Read(Path.Combine("src", "VideoPlayer.App", "MainWindow.FloatingChrome.cs"));
        Assert.Contains("InitMaximizedInset();", chrome, StringComparison.Ordinal);
        // Panels over the window count from the visible part, not from the window that hangs over the screen edge.
        Assert.Contains("PlayerRoot.SizeChanged +=", chrome, StringComparison.Ordinal);
        Assert.DoesNotMatch(@"(?<![\w.])ActualWidth - ", chrome);
        // The strip that drags the window is counted from the edge that hangs over.
        Assert.Contains("chrome.CaptionHeight = captionFloats ? 0 : (CaptionHeight * Ui) + PlayerRoot.Margin.Top;", chrome, StringComparison.Ordinal);
    }

    [Fact]
    public void A_maximized_window_comes_loose_when_its_title_bar_is_pulled()
    {
        var chrome = RepoSources.Read(Path.Combine("src", "VideoPlayer.App", "MainWindow.FloatingChrome.cs"));
        var bar = chrome[chrome.IndexOf("private void CaptionBar_MouseLeftButtonDown(", StringComparison.Ordinal)..];
        bar = bar[..bar.IndexOf("FindParent<T>(", StringComparison.Ordinal)];
        Assert.Matches(@"WindowState == WindowState\.Maximized\)\s*\{[^}]*ReleaseCapture\(\);\s*SendMessage\([^;]*WmNcLButtonDown, \(IntPtr\)HtCaption", bar);
    }

    [Fact]
    public void Leaving_fullscreen_goes_back_to_a_maximized_window()
    {
        var code = RepoSources.Read(Path.Combine("src", "VideoPlayer.App", "MainWindow.xaml.cs"));
        var exit = code[code.IndexOf("private void ExitFullscreen()", StringComparison.Ordinal)..];
        exit = exit[..exit.IndexOf("_session.ExitFullscreen();", StringComparison.Ordinal)];
        var small = exit.IndexOf("WindowState = WindowState.Normal;", StringComparison.Ordinal);
        var style = exit.IndexOf("WindowStyle = _windowedStyle;", StringComparison.Ordinal);
        var large = exit.IndexOf("WindowState = WindowState.Maximized;", StringComparison.Ordinal);
        Assert.True(small > 0 && small < style && style < large);
        Assert.Contains("if (_windowedState == WindowState.Maximized)", exit, StringComparison.Ordinal);
    }
}
