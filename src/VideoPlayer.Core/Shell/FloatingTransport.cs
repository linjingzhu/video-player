namespace VideoPlayer.Core.Shell;

/// <summary>The compact floating controller: one width, narrower only when the window has no room for it.</summary>
public static class FloatingTransport
{
    /// <summary>From the window's bottom edge to the controller's top: what sits over the picture's lower part stays above this.</summary>
    public static double Reach(double uiScale) => (SeriesOn.TransportHeightPx * uiScale) + SeriesOn.FullscreenTransportInsetPx;

    public static double Width(double windowWidth, double uiScale)
        => Math.Max(0, Math.Min(SeriesOn.FloatingTransportWidthPx * uiScale, windowWidth - (SeriesOn.FullscreenTransportInsetPx * 2)));

    /// <summary>
    /// Is the controller blurred glass? The blur fills its whole window, so it needs Windows to really round that window: Windows 11,
    /// which knows the setting, drawing the desktop on a graphics card. On Windows 10, over remote desktop and in a virtual machine the
    /// glass would stand in a dark square, so the controller paints a nearly solid panel with its own round corners there.
    /// </summary>
    /// <param name="renderTier">WPF's rendering tier: 0 when no graphics card draws.</param>
    public static bool UsesGlass(bool windowsKnowsRounding, int renderTier) => windowsKnowsRounding && renderTier > 0;
}
