using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Shell;
using VideoPlayer.Core.Shell;

namespace VideoPlayer.App;

/// <summary>
/// Rounds the outer window edge. WindowChrome (GlassFrameThickness 0) owns the window region and sets it again on every
/// move and resize, so a region set here would be replaced by a plain rectangle; the radius is handed to WindowChrome
/// instead, which clips the HWND (and the native video window inside it) to a rounded region. A region keeps the
/// WinForms video host (airspace) working, which a transparent layered window would not. Maximized: WindowChrome uses
/// the monitor rectangle; fullscreen removes the chrome and with it the region.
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
        if (WindowChrome.GetWindowChrome(this) is { } chrome)
        {
            chrome.CornerRadius = new CornerRadius(SeriesOn.RadiusWindow);
        }
    }

    /// <summary>
    /// The title bar rounds only its top corners, with the window's radius: docked it lies under the window's rounded top edge, and
    /// floating it is its own window flush with that edge. A maximized window has square corners, so the bar does too.
    /// </summary>
    private CornerRadius CaptionCornerRadius
        => WindowState == WindowState.Maximized
            ? new CornerRadius(0)
            : new CornerRadius(SeriesOn.RadiusWindow, SeriesOn.RadiusWindow, 0, 0);
}
