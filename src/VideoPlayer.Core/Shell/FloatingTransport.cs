using VideoPlayer.Core.Playback;

namespace VideoPlayer.Core.Shell;

/// <summary>The floating controller is as wide as the picture on screen, so its ends line up with the picture's sides.</summary>
public static class FloatingTransport
{
    /// <summary>From the window's bottom edge to the controller's top: what sits over the picture's lower part stays above this.</summary>
    public static double Reach(double uiScale) => (SeriesOn.TransportHeightPx * uiScale) + SeriesOn.FullscreenTransportInsetPx;

    /// <param name="stageWidth">The area the video is drawn in, black bars included.</param>
    /// <param name="videoWidth">The size the video asks for, with its aspect ratio and rotation applied; 0 while it is not known.</param>
    /// <param name="minimum">What the buttons need: a tall or tiny picture gets a controller wider than itself.</param>
    public static double Width(double stageWidth, double stageHeight, double videoWidth, double videoHeight, string? fitMode, double minimum)
    {
        if (stageWidth <= 0 || stageHeight <= 0)
        {
            return 0;
        }

        var picture = 0d;
        if (videoWidth > 0 && videoHeight > 0)
        {
            // The two filling modes leave no bars at the sides.
            picture = FitModes.Normalize(fitMode) == FitModes.Contain
                ? Math.Min(stageWidth, stageHeight * videoWidth / videoHeight)
                : stageWidth;
        }

        return Math.Min(stageWidth, Math.Max(picture, minimum));
    }
}
