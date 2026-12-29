using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
using VideoPlayer.Core.Shell;

namespace VideoPlayer.App;

/// <summary>
/// Frosted-glass look for the floating controller. It is its own HWND over the native video window, so the blur is asked of the window
/// manager (acrylic blur-behind), which also rounds the window to the panel's outline (see DwmCornerRadiusDip). The panel itself then
/// only paints a soft top highlight and a hairline edge. Where Windows does not round the window (<see cref="FloatingTransport.UsesGlass"/>)
/// there is no blur, and the panel paints a nearly solid fill of the same colour.
/// </summary>
public partial class MainWindow
{
    [StructLayout(LayoutKind.Sequential)]
    private struct AccentPolicy
    {
        public int AccentState;
        public int AccentFlags;
        public uint GradientColor;
        public int AnimationId;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WindowCompositionAttributeData
    {
        public int Attribute;
        public IntPtr Data;
        public int SizeOfData;
    }

    [DllImport("user32.dll")]
    private static extern int SetWindowCompositionAttribute(IntPtr hwnd, ref WindowCompositionAttributeData data);

    // Windows 11 rounds a window by 8 DIP when asked, and clips the acrylic backdrop to that outline. Nothing else clips it, a window
    // region neither: the tint stays on the whole rectangle and shows as a dark square outside each rounded corner.
    private const int DwmWindowCornerPreference = 33;
    private const int DwmRoundCorners = 2;
    private const int DwmDoNotRound = 1;
    private const double DwmCornerRadiusDip = SeriesOn.FullscreenTransportRadiusPx;

    /// <summary>The floating panels are drawn with the radius Windows rounds their window by, so the two edges coincide after the scale.</summary>
    private const double PanelRadius = DwmCornerRadiusDip / Ui;

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    private const int WcaAccentPolicy = 19;
    private const int AccentEnableAcrylicBlurBehind = 4;

    /// <summary>Tint over the blur, as AABBGGRR: <c>#262628</c> at 80%, so white icons stay readable over a bright picture.</summary>
    private const uint GlassTint = 0xCC282626;

    /// <summary>The controller's window is blurred glass now; <see cref="ApplyChromeVisibility"/> paints the panel to match.</summary>
    private bool _transportIsGlass;

    private void InitGlassPopups()
    {
        foreach (var popup in new[] { FullscreenTransportPopup, CaptionPopup })
        {
            var captured = popup;
            captured.Opened += (_, _) => Dispatcher.BeginInvoke(new Action(() => ApplyGlass(captured)));
        }
    }

    private void ApplyGlass(Popup popup)
    {
        if (!popup.IsOpen || popup.Child is not FrameworkElement child || PresentationSource.FromVisual(child) is not HwndSource source)
        {
            return;
        }

        var hwnd = source.Handle;
        var round = popup == CaptionPopup ? DwmDoNotRound : DwmRoundCorners;
        var rounds = DwmSetWindowAttribute(hwnd, DwmWindowCornerPreference, ref round, sizeof(int)) == 0;
        // The title bar is opaque and rounds only its top corners in its own drawing (see CaptionCornerRadius). The acrylic would
        // paint its tint over the whole window rectangle, the cut-away corners too, and Windows can only round all four corners.
        if (popup != CaptionPopup)
        {
            _transportIsGlass = FloatingTransport.UsesGlass(rounds, RenderCapability.Tier >> 16) && EnableAcrylic(hwnd);
            ApplyChromeVisibility();
        }
    }

    private static bool EnableAcrylic(IntPtr hwnd)
    {
        var accent = new AccentPolicy { AccentState = AccentEnableAcrylicBlurBehind, AccentFlags = 2, GradientColor = GlassTint };
        var size = Marshal.SizeOf(accent);
        var pointer = Marshal.AllocHGlobal(size);
        try
        {
            Marshal.StructureToPtr(accent, pointer, false);
            var data = new WindowCompositionAttributeData { Attribute = WcaAccentPolicy, Data = pointer, SizeOfData = size };
            return SetWindowCompositionAttribute(hwnd, ref data) != 0;
        }
        finally
        {
            Marshal.FreeHGlobal(pointer);
        }
    }
}
