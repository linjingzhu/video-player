namespace VideoPlayer.Core.Shell;

/// <summary>The compact floating controller: one width, narrower only when the window has no room for it.</summary>
public static class FloatingTransport
{
    /// <summary>From the window's bottom edge to the controller's top: what sits over the picture's lower part stays above this.</summary>
    public static double Reach(double uiScale) => (SeriesOn.TransportHeightPx * uiScale) + SeriesOn.FullscreenTransportInsetPx;

    public static double Width(double windowWidth, double uiScale)
        => Math.Max(0, Math.Min(SeriesOn.FloatingTransportWidthPx * uiScale, windowWidth - (SeriesOn.FullscreenTransportInsetPx * 2)));
}
