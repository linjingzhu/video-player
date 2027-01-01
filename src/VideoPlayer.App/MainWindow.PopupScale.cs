using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace VideoPlayer.App;

/// <summary>
/// WPF draws a popup at the scale of the monitor its window was first made on, which need not be the scale of the window it
/// hangs over: a title bar made on a 100% screen covered two thirds of the window on a 150% one, and the controller stood left
/// of the middle. The floating panels are scaled by the difference, and their popups are given their size in the popup's units.
/// </summary>
public partial class MainWindow
{
    private void InitPopupScale()
    {
        FollowPopupScale(FullscreenTransportPopup, TransportBar, PlaceFloatingTransport);
        FollowPopupScale(CaptionPopup, CaptionBar, PlaceFloatingCaption);
        FollowPopupScale(SidebarPopup, SidebarPanel, () => PlaceSidebarPopup(true));
        FollowPopupScale(QuickMenuPopup, QuickMenuPanelControl, RefreshQuickMenuState);
    }

    private void FollowPopupScale(Popup popup, FrameworkElement panel, Action place)
        => popup.Opened += (_, _) =>
        {
            // The popup's scale is known only once it is open. One that grows after opening can go on drawing at its first size,
            // so it is opened again at the right one; the second time nothing changes.
            var before = panel.LayoutTransform;
            place();
            if (!ReferenceEquals(before, panel.LayoutTransform) && popup.IsOpen)
            {
                popup.IsOpen = false;
                popup.IsOpen = true;
            }
        };

    /// <summary>Gives the panel its size on the window's monitor and returns how much larger its popup has to be: 1 when docked
    /// or when both have the same scale.</summary>
    private double ScaleForPopup(FrameworkElement panel)
    {
        var window = VisualTreeHelper.GetDpi(this).DpiScaleX;
        var shown = VisualTreeHelper.GetDpi(panel).DpiScaleX;
        var factor = shown > 0 && Math.Abs(window - shown) > 0.01 ? window / shown : 1;
        if (factor == 1)
        {
            panel.LayoutTransform = UiScaleTransform;
        }
        else if (panel.LayoutTransform is not ScaleTransform current || ReferenceEquals(current, UiScaleTransform)
                 || Math.Abs(current.ScaleX - (Ui * factor)) > 0.001)
        {
            panel.LayoutTransform = new ScaleTransform(Ui * factor, Ui * factor);
        }

        return factor;
    }
}
