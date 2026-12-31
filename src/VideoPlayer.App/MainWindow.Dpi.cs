using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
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
        => DpiChanged += (_, e) =>
        {
            // The same routed event bubbles up from every Image that joins the tree on a monitor whose scale differs from
            // the primary one (playlist thumbnails); only the window's own change is a move to another scale.
            if (ReferenceEquals(e.OriginalSource, this))
            {
                Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(FollowDpiChange));
            }
        };

    /// <summary>
    /// A window dragged to another monitor can change its pixel size after the scale change was followed, and then the video
    /// panel keeps the other monitor's size: the picture ends short of the window or hangs out of it. Asked on every tick,
    /// so it does not matter in which order Windows told.
    /// </summary>
    private void KeepVideoOnStage()
    {
        if (WindowState == WindowState.Minimized || !PlayerHost.IsVisible || IsVideoOnStage())
        {
            return;
        }

        PlayerHost.UpdateWindowPos();
        // The panel fills the window that holds it, but is given its size only when that one changes, so it is given it here.
        if (_engine.Host.Parent is { } holder)
        {
            _engine.Host.Bounds = holder.ClientRectangle;
        }

        if (!IsVideoOnStage())
        {
            PlaceVideoAgain();
        }
    }

    private bool IsVideoOnStage()
    {
        var from = PlayerHost.PointToScreen(new Point(0, 0));
        var to = PlayerHost.PointToScreen(new Point(PlayerHost.ActualWidth, PlayerHost.ActualHeight));
        foreach (var handle in new[] { PlayerHost.Handle, _engine.Host.Handle })
        {
            // Two pixels: layout in DIP does not land on whole pixels at every scale.
            if (GetWindowRect(handle, out var shown)
                && (Math.Abs(shown.Left - from.X) > 2 || Math.Abs(shown.Top - from.Y) > 2
                    || Math.Abs(shown.Right - to.X) > 2 || Math.Abs(shown.Bottom - to.Y) > 2))
            {
                return false;
            }
        }

        return true;
    }

    private void PlaceVideoAgain()
    {
        // A one-pixel change of the stage's padding gives the video panel a new rectangle, so it is placed again at the new scale.
        var padding = VideoHostBorder.Padding;
        VideoHostBorder.Padding = new Thickness(padding.Left, padding.Top, padding.Right + 1, padding.Bottom);
        VideoHostBorder.UpdateLayout();
        VideoHostBorder.Padding = padding;
        VideoHostBorder.UpdateLayout();
    }

    private void FollowDpiChange()
    {
        FollowMonitorScale();
        PlaceVideoAgain();

        // A popup window is created on its monitor at that monitor's scale; open ones are opened again on the new monitor.
        // Closing a popup destroys its window and the keyboard focus inside it; the focused element gets it back afterwards.
        var focused = Keyboard.FocusedElement as UIElement;
        var focusWasInPopup = false;
        foreach (var popup in DpiFollowPopups())
        {
            if (popup.IsOpen)
            {
                focusWasInPopup |= popup.Child is { IsKeyboardFocusWithin: true };
                popup.IsOpen = false;
                popup.IsOpen = true;
            }
        }

        ApplyChromeVisibility();
        ApplySidebar();
        UpdateOverlayPopup();
        if (focusWasInPopup)
        {
            FocusAgain(focused);
        }
    }

    private Popup[] DpiFollowPopups()
        => new[] { SidebarPopup, FullscreenTransportPopup, CaptionPopup, OverlayTopPopup, OverlayTopLeftPopup, OverlayBottomRightPopup, OverlayTopRightPopup, OverlayRightPopup, OverlayCenterPopup };
}
