using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using VideoPlayer.Core.Shell;

namespace VideoPlayer.App;

/// <summary>
/// The chrome is drawn at its design size and enlarged by <see cref="SeriesOn.UiScale"/> with a layout transform, so the
/// token sizes in <see cref="SeriesOn"/> stay the design values and one constant changes every panel. The video host is
/// never scaled; only the WPF panels around and over it.
/// </summary>
public partial class MainWindow
{
    private const double Ui = SeriesOn.UiScale;

    private static readonly ScaleTransform UiScaleTransform = CreateUiScaleTransform();

    private static ScaleTransform CreateUiScaleTransform()
    {
        var transform = new ScaleTransform(Ui, Ui);
        transform.Freeze();
        return transform;
    }

    private void ApplyUiScale()
    {
        foreach (FrameworkElement panel in new FrameworkElement[]
                 {
                     CaptionBar, TransportBar, QuickMenuPanelControl, SidebarPanel, EmptyStartPanel,
                     OverlayTopLayer, OverlayTopLeftLayer, OverlayBottomRightLayer, OverlayTopRightLayer, OverlayRightLayer, OverlayCenterLayer,
                 })
        {
            panel.LayoutTransform = UiScaleTransform;
        }
    }

    private static void ScaleMenu(ContextMenu menu) => menu.LayoutTransform = UiScaleTransform;
}
