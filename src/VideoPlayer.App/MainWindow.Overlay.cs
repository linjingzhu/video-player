using System.Windows;

namespace VideoPlayer.App;

/// <summary>
/// The native video panel (WindowsFormsHost) always paints above the WPF content of its own window, so a sheet or a
/// notice laid over it in that window is hidden behind the picture even though it is in the UI tree and the screen
/// reader sees it. Everything that has to be seen over the picture therefore lives in one transparent popup window,
/// the way the floating controller and the caption do. Subtitles are not part of it: mpv draws them itself.
/// </summary>
public partial class MainWindow
{
    private const double NoticeGap = 16;

    private bool AnyOverlayVisible()
        => OverlaySkip.Visibility == Visibility.Visible
           || SkipCapsule.Visibility == Visibility.Visible
           || NextCtaPanel.Visibility == Visibility.Visible
           || CaptureBanner.Visibility == Visibility.Visible
           || CaptureSheet.Visibility == Visibility.Visible
           || JumpSecondsOverlay.Visibility == Visibility.Visible
           || SubtitleSheet.Visibility == Visibility.Visible
           || ClipBanner.Visibility == Visibility.Visible
           || ClipOverlay.Visibility == Visibility.Visible;

    /// <summary>Opens the overlay window while something in it is showing, sized to the picture area; closes it otherwise.</summary>
    private void UpdateOverlayPopup()
    {
        // A floating caption pill sits over the top of the picture while paused; the notices start below it.
        var top = _captionInPopup ? FloatingGap + CaptionHeight + 8 : NoticeGap;
        ClipBanner.Margin = new Thickness(0, top, 0, 0);
        CaptureBanner.Margin = new Thickness(0, top, 0, 0);

        OverlayLayer.Width = Math.Max(0, VideoHostBorder.ActualWidth);
        OverlayLayer.Height = Math.Max(0, VideoHostBorder.ActualHeight);
        OverlayPopup.IsOpen = AnyOverlayVisible()
                              && IsActive
                              && WindowState != WindowState.Minimized
                              && VideoHostBorder.IsVisible;
    }
}
