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

    private void FollowDpiChange()
    {
        // A one-pixel change of the stage's padding gives the video panel a new rectangle, so it is placed again at the new scale.
        var padding = VideoHostBorder.Padding;
        VideoHostBorder.Padding = new Thickness(padding.Left, padding.Top, padding.Right + 1, padding.Bottom);
        VideoHostBorder.UpdateLayout();
        VideoHostBorder.Padding = padding;
        VideoHostBorder.UpdateLayout();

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
        UpdateOverlayPopup();
        if (focusWasInPopup && focused is not null)
        {
            Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() =>
            {
                if (focused.IsVisible)
                {
                    focused.Focus();
                }
            }));
        }
    }

    private Popup[] DpiFollowPopups()
        => new[] { SidebarPopup, FullscreenTransportPopup, CaptionPopup, OverlayTopPopup, OverlayTopLeftPopup, OverlayBottomRightPopup, OverlayTopRightPopup, OverlayRightPopup, OverlayCenterPopup };
}
