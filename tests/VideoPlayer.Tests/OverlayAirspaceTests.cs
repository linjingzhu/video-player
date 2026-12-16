namespace VideoPlayer.Tests;

// Answers: is everything that has to be seen over the picture placed in its own window, not behind the video panel?
// The native video panel paints above the WPF content of its own window, so a sheet or notice placed there exists in the
// UI tree (and the screen reader finds it) yet nobody can see it. Source-text checks only: the picture itself has to be
// looked at on a real screen (a window capture does not show this).
public class OverlayAirspaceTests
{
    private static readonly string[] SeenOverTheVideo =
    {
        "OverlaySkip", "VideoOverlayStack", "SkipCapsule", "NextCtaPanel", "CaptureBanner", "CaptureSheet",
        "JumpSecondsOverlay", "JumpSecondsSheet", "SubtitleSheet", "ClipBanner", "ClipOverlay", "ClipSheet",
    };

    private static string Xaml()
        => RepoSources.Read(Path.Combine("src", "VideoPlayer.App", "MainWindow.xaml"));

    private static (int Start, int End) PopupSpan(string xaml)
    {
        var start = xaml.IndexOf("<Popup x:Name=\"OverlayPopup\"", StringComparison.Ordinal);
        Assert.True(start > 0, "the overlay popup is missing from MainWindow.xaml");
        var end = xaml.IndexOf("</Popup>", start, StringComparison.Ordinal);
        Assert.True(end > start);
        return (start, end);
    }

    [Fact]
    public void Sheets_and_notices_live_in_the_overlay_popup()
    {
        var xaml = Xaml();
        var (start, end) = PopupSpan(xaml);
        foreach (var name in SeenOverTheVideo)
        {
            var at = xaml.IndexOf($"x:Name=\"{name}\"", StringComparison.Ordinal);
            Assert.True(at > start && at < end, $"{name} must be inside the overlay popup, not behind the video panel");
        }
    }

    [Fact]
    public void The_subtitle_text_blocks_stay_out_of_the_popup_because_mpv_draws_the_subtitles()
    {
        var xaml = Xaml();
        var (start, end) = PopupSpan(xaml);
        foreach (var name in new[] { "OverlaySubtitle", "OverlaySecondarySubtitle" })
        {
            var at = xaml.IndexOf($"x:Name=\"{name}\"", StringComparison.Ordinal);
            Assert.True(at > 0 && (at < start || at > end), $"{name} would show every cue twice if it moved into the popup");
        }
    }

    [Fact]
    public void The_popup_opens_only_while_something_in_it_shows_and_the_window_is_active()
    {
        var code = RepoSources.Read(Path.Combine("src", "VideoPlayer.App", "MainWindow.Overlay.cs"));
        Assert.Contains("OverlayPopup.IsOpen = AnyOverlayVisible()", code, StringComparison.Ordinal);
        Assert.Contains("&& IsActive", code, StringComparison.Ordinal);
        Assert.Contains("VideoHostBorder.IsVisible", code, StringComparison.Ordinal);
        foreach (var name in new[] { "ClipOverlay", "CaptureSheet", "SubtitleSheet", "JumpSecondsOverlay", "ClipBanner", "CaptureBanner", "NextCtaPanel", "SkipCapsule", "OverlaySkip" })
        {
            Assert.Contains($"{name}.Visibility == Visibility.Visible", code, StringComparison.Ordinal);
        }

        var main = RepoSources.Read(Path.Combine("src", "VideoPlayer.App", "MainWindow.xaml.cs"));
        Assert.Contains("UpdateOverlayPopup();", main, StringComparison.Ordinal);
    }
}
