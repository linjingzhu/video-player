using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using VideoPlayer.Core.Shell;

namespace VideoPlayer.App;

/// <summary>
/// Rounds the outer window edge by clipping the HWND to a rounded region. A window region keeps the
/// WinForms video host (airspace) working, which a transparent layered window would not.
/// </summary>
public partial class MainWindow
{
    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hWnd, out NativeRect rect);

    [DllImport("user32.dll")]
    private static extern int SetWindowRgn(IntPtr hWnd, IntPtr region, bool redraw);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(IntPtr obj);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateRoundRectRgn(int left, int top, int right, int bottom, int ellipseWidth, int ellipseHeight);

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        public int Left, Top, Right, Bottom;
    }

    private void InitRoundedCorners()
    {
        SourceInitialized += (_, _) => ApplyRoundedCorners();
        SizeChanged += (_, _) => ApplyRoundedCorners();
        StateChanged += (_, _) => ApplyRoundedCorners();
    }

    private void ApplyRoundedCorners()
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero)
        {
            return;
        }

        // Maximized and fullscreen windows fill the screen, so square edges are correct there.
        if (WindowState == WindowState.Maximized || WindowStyle == WindowStyle.None)
        {
            SetWindowRgn(hwnd, IntPtr.Zero, true);
            return;
        }

        if (!GetWindowRect(hwnd, out var r))
        {
            return;
        }

        var scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
        var diameter = (int)Math.Round(SeriesOn.RadiusWindow * 2 * scale);
        var region = CreateRoundRectRgn(0, 0, r.Right - r.Left + 1, r.Bottom - r.Top + 1, diameter, diameter);
        if (SetWindowRgn(hwnd, region, true) == 0)
        {
            DeleteObject(region); // the system only takes ownership when the call succeeds
        }
    }
}
