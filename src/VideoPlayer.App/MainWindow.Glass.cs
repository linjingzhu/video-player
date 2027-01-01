using VideoPlayer.Core.Shell;

namespace VideoPlayer.App;

public partial class MainWindow
{
    private const double DwmCornerRadiusDip = SeriesOn.FullscreenTransportRadiusPx;

    /// <summary>The floating controller's corner, in the chrome's design units.</summary>
    private double PanelRadius => DwmCornerRadiusDip / Ui;
}
