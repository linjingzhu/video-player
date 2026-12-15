using VideoPlayer.Core.Shell;

namespace VideoPlayer.Core.Playback;

public static class FullscreenChromeController
{
    public static readonly TimeSpan IdleHide = TimeSpan.FromSeconds(SeriesOn.FullscreenIdleHideSeconds);

    /// <summary>The controller stays up for the last stretch of a video so the end is never a surprise.</summary>
    public static readonly TimeSpan EndForceShow = TimeSpan.FromSeconds(30);

    public static bool ShouldShow(bool immersive, bool paused, DateTimeOffset now, DateTimeOffset lastActivity, TimeSpan? remaining = null)
    {
        if (!immersive)
        {
            return true;
        }

        if (remaining is { } left && left < EndForceShow)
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
