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
    /// <param name="renderTier">WPF's rendering tier: 0 when no graphics card draws. Windows' own software adapter counts as a full card (2), so this alone does not tell.</param>
    /// <param name="adapterVendor">The PCI vendor of the adapter that draws the desktop; 0 when it is not known.</param>
    public static bool UsesGlass(bool windowsKnowsRounding, bool remoteSession, int renderTier, uint adapterVendor)
        => windowsKnowsRounding && !remoteSession && renderTier > 0 && IsGraphicsCardVendor(adapterVendor);

    // AMD, NVIDIA, Intel and the two numbers of Qualcomm. The adapters of virtual machines and Microsoft's software one have vendors of their own.
    // Only known cards count: a wrong no is still a clean panel, a wrong yes a dark square.
    private static bool IsGraphicsCardVendor(uint vendor) => vendor is 0x1002 or 0x10DE or 0x8086 or 0x5143 or 0x4D4F4351;
}
