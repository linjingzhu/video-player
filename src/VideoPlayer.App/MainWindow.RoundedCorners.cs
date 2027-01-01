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
    /// The title bar draws square corners: docked it lies inside the window's region, and floating its own window is cut
    /// the same way (see <c>CutCaption</c>).
    /// </summary>
    private static CornerRadius CaptionCornerRadius => default;
}
