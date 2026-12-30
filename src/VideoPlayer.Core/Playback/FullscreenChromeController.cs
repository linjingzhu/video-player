using VideoPlayer.Core.Shell;

namespace VideoPlayer.Core.Playback;

public static class FullscreenChromeController
{
    public static readonly TimeSpan IdleHide = TimeSpan.FromSeconds(SeriesOn.FullscreenIdleHideSeconds);

    /// <summary>The controller stays up for the last stretch of a video so the end is never a surprise.</summary>
    public static readonly TimeSpan EndForceShow = TimeSpan.FromSeconds(30);

    public static bool ShouldShow(bool overPicture, bool paused, DateTimeOffset now, DateTimeOffset lastActivity, TimeSpan? remaining = null)
    {
        if (!overPicture)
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

    /// <summary>
    /// The mouse pointer leaves a playing picture after the same idle time as the controls, in a window as in fullscreen. It stays while
    /// someone may be looking for it: off the picture, with a menu or a sheet open, or with another program in front.
    /// </summary>
    public static bool ShouldHidePointer(bool playing, bool overPicture, bool windowActive, bool menuOrSheetOpen, DateTimeOffset now, DateTimeOffset lastMove)
        => playing && overPicture && windowActive && !menuOrSheetOpen && now - lastMove >= IdleHide;

    /// <summary>
    /// What a click on the picture still waits before it plays or pauses: until no second press can turn it into a double click.
    /// Windows counts that time from press to press, so a button held down for a while has waited already.
    /// </summary>
    public static TimeSpan ClickWait(TimeSpan doubleClickTime, TimeSpan sincePress)
        => sincePress < doubleClickTime ? doubleClickTime - sincePress : TimeSpan.Zero;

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
