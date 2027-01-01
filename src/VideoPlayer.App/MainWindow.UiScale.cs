using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using VideoPlayer.Core.Shell;

namespace VideoPlayer.App;

/// <summary>
/// The chrome is drawn at its design size times <see cref="SeriesOn.UiScale"/> and <see cref="SeriesOn.ChromePixelsFor"/>
/// in screen pixels: the monitor's own scale is taken out with a layout transform, so a screen below 150% gets the panels at
/// their 125% size and one of 150% or more at their 150% size. The video host is never scaled; only the WPF panels around and over it.
/// </summary>
public partial class MainWindow
{
    private double _monitorScale = 1;

    private double Ui => SeriesOn.UiScale * SeriesOn.ChromePixelsFor(_monitorScale) / _monitorScale;

    // Not frozen: a move to a monitor with another scale changes it, and every panel that holds it is laid out again.
    private readonly ScaleTransform UiScaleTransform = new(SeriesOn.UiScale, SeriesOn.UiScale);

    private void FollowMonitorScale()
    {
        _monitorScale = VisualTreeHelper.GetDpi(this).DpiScaleX;
        UiScaleTransform.ScaleX = Ui;
        UiScaleTransform.ScaleY = Ui;
    }

    private void ApplyUiScale()
    {
        foreach (FrameworkElement panel in new FrameworkElement[]
                 {
                     CaptionBar, TransportBar, QuickMenuPanelControl, SidebarPanel, EmptyStartPanel, SeriesPage,
                     OverlayTopLayer, OverlayTopLeftLayer, OverlayBottomRightLayer, OverlayTopRightLayer, OverlayRightLayer, OverlayCenterLayer,
                 })
        {
            panel.LayoutTransform = UiScaleTransform;
        }

        SourceInitialized += (_, _) => FollowMonitorScale();
    }

    private void ScaleMenu(ContextMenu menu) => menu.LayoutTransform = UiScaleTransform;
}
