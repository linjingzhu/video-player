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
                     ("bottom", left, (screen.Bottom / scale) - (_window.ActualHeight / 2))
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
            _window.Left = left;
            _window.Top = top;
            await Wait(500);
        }

        Expect(Math.Abs(OnScreen("TransportBar").Width - Math.Min(FloatingTransport.Width(whole.Width / scale, SeriesOn.UiScale) * scale, whole.Width)) <= 2,
            $"back on the screen the controller is {OnScreen("TransportBar").Width:0} wide");
    }
}
