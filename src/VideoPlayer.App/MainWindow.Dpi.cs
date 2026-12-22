using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;

namespace VideoPlayer.App;

/// <summary>
/// Moving the window to a monitor with another scale (100% ↔ 150%). The window's size in DIP stays the same, and the native
/// video panel (HwndHost) places its HWND again only when its layout rectangle in DIP changes, so it kept the old monitor's
/// pixel size and position. The floating panels are their own windows and were drawn at the old scale too.
/// </summary>
public partial class MainWindow
{
    private void InitDpiFollow()
        => DpiChanged += (_, _) => Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(FollowDpiChange));

    private void FollowDpiChange()
    {
        // A one-pixel change of the stage's padding gives the video panel a new rectangle, so it is placed again at the new scale.
        var padding = VideoHostBorder.Padding;
        VideoHostBorder.Padding = new Thickness(padding.Left, padding.Top, padding.Right + 1, padding.Bottom);
        VideoHostBorder.UpdateLayout();
        VideoHostBorder.Padding = padding;
        VideoHostBorder.UpdateLayout();

        // A popup window is created on its monitor at that monitor's scale; open ones are opened again on the new monitor.
        foreach (var popup in DpiFollowPopups())
        {
            if (popup.IsOpen)
            {
                popup.IsOpen = false;
                popup.IsOpen = true;
            }
        }

        ApplyChromeVisibility();
        UpdateOverlayPopup();
    }

    private Popup[] DpiFollowPopups()
        => new[] { SidebarPopup, FullscreenTransportPopup, CaptionPopup, OverlayTopPopup, OverlayTopLeftPopup, OverlayBottomRightPopup, OverlayTopRightPopup, OverlayRightPopup, OverlayCenterPopup };
}
