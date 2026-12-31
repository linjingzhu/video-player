using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using VideoPlayer.Core.Shell;

namespace VideoPlayer.App;

/// <summary>
/// The chrome is drawn at its design size times <see cref="SeriesOn.UiScale"/> in screen pixels, on every monitor: the
/// monitor's own scale is taken out with a layout transform, so a 150% screen does not make the panels larger than a 100%
/// one. The video host is never scaled; only the WPF panels around and over it.
/// </summary>
public partial class MainWindow
{
    private double _monitorScale = 1;

    private double Ui => SeriesOn.UiScale / _monitorScale;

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
