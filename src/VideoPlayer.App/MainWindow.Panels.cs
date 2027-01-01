namespace VideoPlayer.App;

// The panels over the video. The playlist beside the window and the quick menu reach outside it and stay popups.
public partial class MainWindow
{
    private VideoPanel[] VideoPanels()
        => [FullscreenTransportPopup, CaptionPopup, OverlayTopPopup, OverlayTopLeftPopup, OverlayBottomRightPopup, OverlayTopRightPopup, OverlayRightPopup, OverlayCenterPopup];

    private void RefreshVideoPanels()
    {
        foreach (var panel in VideoPanels())
        {
            panel.Refresh();
        }
    }
}
