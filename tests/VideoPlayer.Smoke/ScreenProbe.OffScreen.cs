using VideoPlayer.Core.Shell;

namespace VideoPlayer.Smoke;

// A window hanging over an edge of the screen: WPF pushes a popup back onto the screen, so the floating controller has to be
// placed on the part of the picture that can be seen.
internal static partial class ScreenProbe
{
    private static async Task HalfOffScreen()
    {
        Size(1280, 800);
        if (!_session.Shell.IsPaused)
        {
            Click("PlayButton"); // a paused picture keeps its controller
        }

        await Pointer(0.5, 0.5);
        await Wait(600);
        var screen = System.Windows.Forms.Screen.PrimaryScreen!.WorkingArea; // the taskbar would lie over the controller
        var whole = OnScreen("PlayerRoot");
        var gap = whole.Bottom - OnScreen("TransportBar").Bottom;
        var (left, top) = (_window.Left, _window.Top);
        var scale = System.Windows.Media.VisualTreeHelper.GetDpi(_window).DpiScaleX;
        foreach (var (name, x, y) in new[]
                 {
                     ("right", (screen.Right / scale) - (_window.ActualWidth / 2), top),
                     ("left", (screen.Left / scale) - (_window.ActualWidth / 2), top),
                     ("bottom", left, (screen.Bottom / scale) - (_window.ActualHeight / 2)),
                     ("top", left, (screen.Top / scale) - (_window.ActualHeight / 2))
                 })
        {
            // Moved while the controller is up, as a drag does it: it has to follow.
            _window.Left = x;
            _window.Top = y;
            await Wait(700);
            var seen = System.Windows.Rect.Intersect(OnScreen("PlayerRoot"), new System.Windows.Rect(screen.Left, screen.Top, screen.Width, screen.Height));
            var bar = OnScreen("TransportBar");
            Console.WriteLine($"         half off {name}: picture seen {seen}, controller {bar}");
            RequireDrawn("TransportBar");
            Expect(Math.Abs((bar.Left + (bar.Width / 2)) - (seen.Left + (seen.Width / 2))) <= 2
                    && bar.Left >= seen.Left - 1 && bar.Right <= seen.Right + 1
                    && Math.Abs((seen.Bottom - bar.Bottom) - gap) <= 2,
                $"half off the {name} edge the controller is at {bar}, the picture that can be seen at {seen} (it stands {gap:0} above the bottom when all is seen)");
            await Shot("38-half-off-" + name);
            await OtherPanelsHalfOff(name, seen);
            _window.Left = left;
            _window.Top = top;
            await Wait(500);
        }

        Expect(Math.Abs(OnScreen("TransportBar").Width - Math.Min(FloatingTransport.Width(whole.Width / scale, SeriesOn.UiScale * SeriesOn.ChromePixelsFor(scale) / scale) * scale, whole.Width)) <= 2,
            $"back on the screen the controller is {OnScreen("TransportBar").Width:0} wide");
    }

    // The title bar, the notices and the playlist are popups as well. Each has to stay over the part of the picture that can be seen;
    // only a playlist that stands beside the window has its own place, at the window's height.
    private static async Task OtherPanelsHalfOff(string edge, System.Windows.Rect seen)
    {
        // As long as a notice with a long file name: wider than half of the window.
        _session.Shell.CaptureBanner.Show(VideoPlayer.Core.Capture.CaptureBannerKind.Failure, string.Join(" ", Enumerable.Repeat("아주 긴 파일 이름", 20)));
        _session.SkipForward();
        Call("RefreshShell");
        await Wait(500);
        foreach (var name in new[] { "CaptionBar", "CaptureBanner", "OverlaySkip" })
        {
            if (!Find(name).IsVisible)
            {
                Console.WriteLine($"         half off {edge}: {name} is not showing");
                continue;
            }

            var at = OnScreen(name);
            Console.WriteLine($"         half off {edge}: {name} {at}");
            Expect(at.Left >= seen.Left - 1 && at.Right <= seen.Right + 1 && at.Top >= seen.Top - 1 && at.Bottom <= seen.Bottom + 1,
                $"half off the {edge} edge {name} is at {at}, outside the picture that can be seen at {seen}");
        }

        if (Find("CaptureBanner").IsVisible && Find("OverlaySkip").IsVisible)
        {
            var (banner, skip) = (OnScreen("CaptureBanner"), OnScreen("OverlaySkip"));
            Expect(!banner.IntersectsWith(skip), $"half off the {edge} edge the skip text at {skip} lies on the notice at {banner}");
        }

        if (Find("CaptionBar").IsVisible)
        {
            var title = OnScreen("CaptionBar");
            foreach (var name in new[] { "CaptureBanner", "OverlaySkip" }.Where(static name => Find(name).IsVisible))
            {
                var at = OnScreen(name);
                Expect(!title.IntersectsWith(at), $"half off the {edge} edge {name} at {at} lies on the title bar at {title}");
            }
        }

        await Shot("38-half-off-" + edge + "-notices", 100);
        _session.DismissCaptureBanner();
        Call("RefreshShell");

        Click("ToggleSidebar_Click");
        await Wait(700);
        var panel = OnScreen("SidebarPanel");
        var window = OnScreen("PlayerRoot");
        var work = System.Windows.Forms.Screen.PrimaryScreen!.WorkingArea;
        var beside = panel.Left >= window.Right - 1;
        Console.WriteLine($"         half off {edge}: playlist {panel}, window {window}, beside {beside}");
        Expect(beside
                ? Math.Abs(panel.Top - Math.Max(window.Top, work.Top)) <= 2 && panel.Right <= work.Right + 1
                : panel.Left >= seen.Left - 1 && panel.Right <= seen.Right + 1 && panel.Top >= seen.Top - 1 && panel.Bottom <= seen.Bottom + 1,
            $"half off the {edge} edge the playlist is at {panel} (beside {beside}), the window at {window}, the picture that can be seen at {seen}");
        await Shot("38-half-off-" + edge + "-playlist", 100);
        Click("ToggleSidebar_Click");
        await Wait(300);
    }
}
