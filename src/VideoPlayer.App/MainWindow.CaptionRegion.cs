using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;

namespace VideoPlayer.App;

/// <summary>
/// The floating title bar is its own window over the top of the player's. It is cut with a copy of the region WindowChrome
/// gave the player, so the two edges are the same pixels. A corner the bar drew itself did not match: the region's radius is
/// half the number handed to WindowChrome, and the picture showed around the rounder bar.
/// </summary>
public partial class MainWindow
{
    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateRectRgn(int left, int top, int right, int bottom);

    [DllImport("gdi32.dll")]
    private static extern int CombineRgn(IntPtr into, IntPtr first, IntPtr second, int mode);

    [DllImport("gdi32.dll")]
    private static extern int OffsetRgn(IntPtr region, int x, int y);

    [DllImport("user32.dll")]
    private static extern int GetWindowRgn(IntPtr window, IntPtr region);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(IntPtr handle);

    [DllImport("user32.dll")]
    private static extern int SetWindowRgn(IntPtr window, IntPtr region, bool redraw);

    private void InitCaptionRegion()
    {
        CaptionPopup.Opened += (_, _) => CutCaptionLater();
        CaptionBar.SizeChanged += (_, _) => CutCaptionLater();
    }

    private void CutCaptionLater() => Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(CutCaption));

    private void CutCaption()
    {
        if (!_captionInPopup || !CaptionPopup.IsOpen || PresentationSource.FromVisual(CaptionBar) is not HwndSource source
            || !GetWindowRect(source.Handle, out var bar))
        {
            return;
        }

        var player = new WindowInteropHelper(this).Handle;
        var region = CreateRectRgn(0, 0, 0, 0);
        // Without a region (maximized) the player is square, and so is the bar.
        if (!GetWindowRect(player, out var window) || GetWindowRgn(player, region) == 0)
        {
            DeleteObject(region);
            region = IntPtr.Zero;
        }
        else
        {
            const int and = 1;
            var own = CreateRectRgn(0, 0, bar.Right - bar.Left, bar.Bottom - bar.Top);
            OffsetRgn(region, window.Left - bar.Left, window.Top - bar.Top);
            CombineRgn(region, region, own, and);
            DeleteObject(own);
        }

        // Windows owns the region once it has taken it.
        if (SetWindowRgn(source.Handle, region, true) == 0 && region != IntPtr.Zero)
        {
            DeleteObject(region);
        }
    }
}
