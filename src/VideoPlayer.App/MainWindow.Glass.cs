using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
using VideoPlayer.Core.Shell;

namespace VideoPlayer.App;

/// <summary>
/// Frosted-glass look for the floating header and controller. Each popup is its own HWND floating over the native video
/// window, so the blur is asked of the window manager (acrylic blur-behind) and the window is rounded to the panel's
/// outline (see DwmCornerRadiusDip). The panel itself only paints a light tint, a soft top highlight and a hairline edge.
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

    // Windows 11 rounds a window by 8 DIP when asked, and clips the acrylic backdrop to that outline. The window region does not clip
    // the acrylic: its tint stays on the whole rectangle and shows as a dark square outside each rounded corner. Older Windows has no
    // such attribute and keeps the region.
    private const int DwmWindowCornerPreference = 33;
    private const int DwmRoundCorners = 2;
    private const int DwmDoNotRound = 1;
    private const double DwmCornerRadiusDip = SeriesOn.FullscreenTransportRadiusPx;

    /// <summary>The floating panels are drawn with the radius Windows rounds their window by, so the two edges coincide after the scale.</summary>
    private const double PanelRadius = DwmCornerRadiusDip / Ui;

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    private bool _glassNeedsRegion;

    private const int WcaAccentPolicy = 19;
    private const int AccentEnableAcrylicBlurBehind = 4;
    private const int AccentEnableBlurBehind = 3;

    /// <summary>Tint over the blur, as AABBGGRR: a dark graphite at about 45% so the picture shows through softly.</summary>
    private const uint GlassTint = 0x73332E2C;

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
        // The title bar is opaque and rounds only its top corners in its own drawing (see CaptionCornerRadius). The acrylic would
        // paint its tint over the whole window rectangle, the cut-away corners too, and Windows can only round all four corners.
        if (popup != CaptionPopup)
        {
            EnableBlur(hwnd, AccentEnableAcrylicBlurBehind);
        }

        var round = popup == CaptionPopup ? DwmDoNotRound : DwmRoundCorners;
        var applied = DwmSetWindowAttribute(hwnd, DwmWindowCornerPreference, ref round, sizeof(int)) == 0;
        if (popup != CaptionPopup)
        {
            _glassNeedsRegion = !applied;
            if (_glassNeedsRegion)
            {
                RoundGlassRegion(popup, hwnd, source);
            }
        }

        child.SizeChanged -= GlassChildSizeChanged;
        child.SizeChanged += GlassChildSizeChanged;
    }

    private void GlassChildSizeChanged(object sender, SizeChangedEventArgs e)
    {
        var popup = sender == TransportBar ? FullscreenTransportPopup : CaptionPopup;
        if (_glassNeedsRegion && sender == TransportBar && popup.IsOpen && PresentationSource.FromVisual((Visual)sender) is HwndSource source)
        {
            RoundGlassRegion(popup, source.Handle, source);
        }
    }

    private static void EnableBlur(IntPtr hwnd, int state)
    {
        var accent = new AccentPolicy { AccentState = state, AccentFlags = 2, GradientColor = GlassTint };
        var size = Marshal.SizeOf(accent);
        var pointer = Marshal.AllocHGlobal(size);
        try
        {
            Marshal.StructureToPtr(accent, pointer, false);
            var data = new WindowCompositionAttributeData { Attribute = WcaAccentPolicy, Data = pointer, SizeOfData = size };
            if (SetWindowCompositionAttribute(hwnd, ref data) == 0 && state == AccentEnableAcrylicBlurBehind)
            {
                // Older builds have no acrylic; plain blur-behind is the nearest look.
                EnableBlur(hwnd, AccentEnableBlurBehind);
            }
        }
        finally
        {
            Marshal.FreeHGlobal(pointer);
        }
    }

    private void RoundGlassRegion(Popup popup, IntPtr hwnd, HwndSource source)
    {
        if (!GetWindowRect(hwnd, out var rect))
        {
            return;
        }

        var scale = source.CompositionTarget?.TransformToDevice.M11 ?? VisualTreeHelper.GetDpi(this).DpiScaleX;
        var diameter = (int)Math.Round(DwmCornerRadiusDip * 2 * scale);
        var region = CreateRoundRectRgn(0, 0, rect.Right - rect.Left + 1, rect.Bottom - rect.Top + 1, diameter, diameter);
        if (SetWindowRgn(hwnd, region, true) == 0)
        {
            DeleteObject(region);
        }
    }
}
