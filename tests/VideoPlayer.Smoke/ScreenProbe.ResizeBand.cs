using System.Runtime.InteropServices;
using System.Windows.Interop;
using VideoPlayer.Core.Shell;

namespace VideoPlayer.Smoke;

// The picture fills the window up to its edges, and the edges still resize it: asked at a point there, Windows has to find the
// window itself and the window has to call the point its frame.
internal static partial class ScreenProbe
{
    private static void ResizesFromTheEdgesOfThePicture()
    {
        var window = new WindowInteropHelper(_window).Handle;
        var whole = OnScreen("PlayerRoot");
        var (midX, midY) = ((int)(whole.Left + (whole.Width / 2)), (int)(whole.Top + (whole.Height / 2)));
        var (left, right, bottom) = ((int)whole.Left + 2, (int)whole.Right - 3, (int)whole.Bottom - 3);
        foreach (var (name, x, y, frame) in new[]
                 {
                     ("left edge", left, midY, 10),
                     ("right edge", right, midY, 11),
                     ("bottom edge", midX, bottom, 15),
                     ("bottom left corner", left, bottom, 16),
                     ("bottom right corner", right, bottom, 17)
                 })
        {
            var found = WindowFromPoint(new ScreenPoint { X = x, Y = y });
            var hit = found == window ? (long)SendMessageW(window, 0x0084, IntPtr.Zero, (IntPtr)((y << 16) | (x & 0xFFFF))) : 0;
            Console.WriteLine($"         {name} of the picture: {(found == window ? "the window" : "another window")}, hit test {hit}");
            Expect(hit == frame, $"the {name} of the picture does not resize the window (hit test {hit}, expected {frame})");
        }

        Expect(WindowFromPoint(new ScreenPoint { X = midX, Y = midY }) != window, "the middle of the picture no longer takes the mouse itself");
    }

    // The controller has its design height at 125% on a screen below 150%, and at 150% on the others.
    private static void HasTheSizeForTheScale()
    {
        var bar = OnScreen("TransportBar").Height;
        Console.WriteLine($"         controller {bar:0.#} px high");
        var scale = System.Windows.Media.VisualTreeHelper.GetDpi(_window).DpiScaleX;
        var design = SeriesOn.TransportHeightPx * SeriesOn.UiScale * SeriesOn.ChromePixelsFor(scale);
        Expect(Math.Abs(bar - design) <= 1.5, $"the controller is {bar:0.#} px high instead of {design:0}");
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ScreenPoint
    {
        public int X;
        public int Y;
    }

    [DllImport("user32.dll")]
    private static extern IntPtr WindowFromPoint(ScreenPoint point);

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessageW(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam);
}
