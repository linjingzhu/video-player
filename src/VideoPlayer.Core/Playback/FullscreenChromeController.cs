using VideoPlayer.Core.Shell;

namespace VideoPlayer.Core.Playback;

public static class FullscreenChromeController
{
    public static readonly TimeSpan IdleHide = TimeSpan.FromSeconds(SeriesOn.FullscreenIdleHideSeconds);

    public static bool ShouldShow(bool fullscreen, bool paused, DateTimeOffset now, DateTimeOffset lastActivity)
    {
        if (!fullscreen)
        {
            return true;
        }

        if (paused)
        {
            return true;
        }

        return now - lastActivity < IdleHide;
    }

    public static bool ShouldToggleFromDoubleClick(bool onVideoStage, bool onTransportOrMenu)
        => SeriesOn.StageDoubleClickTogglesFullscreen
           && onVideoStage
           && !onTransportOrMenu
           && !SeriesOn.TransportDoubleClickTogglesFullscreen
           && !SeriesOn.MenuDoubleClickTogglesFullscreen;

    public static bool ShouldOpenStageMenuFromRightClick(bool onVideoStage, bool onTransportOrMenu)
        => SeriesOn.StageRightClickOpensExistingMenu
           && onVideoStage
           && !onTransportOrMenu
           && !SeriesOn.TransportRightClickOpensStageMenu
           && !SeriesOn.MenuRightClickOpensStageMenu;
}
