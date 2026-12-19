using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;

namespace VideoPlayer.App;

/// <summary>
/// Frosted-glass look for the floating header and controller. Each popup is its own HWND floating over the native video
/// window, so the blur is asked of the window manager (acrylic blur-behind) and the window is clipped to the panel's rounded
/// outline. The panel itself only paints a light tint, a soft top highlight and a hairline edge.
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
        EnableBlur(hwnd, AccentEnableAcrylicBlurBehind);
        RoundGlassRegion(popup, hwnd, source);
        child.SizeChanged -= GlassChildSizeChanged;
        child.SizeChanged += GlassChildSizeChanged;
    }

    private void GlassChildSizeChanged(object sender, SizeChangedEventArgs e)
    {
        var popup = sender == TransportBar ? FullscreenTransportPopup : CaptionPopup;
        if (popup.IsOpen && PresentationSource.FromVisual((Visual)sender) is HwndSource source)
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
        var diameter = (int)Math.Round(VideoPlayer.Core.Shell.SeriesOn.FullscreenTransportRadiusPx * 2 * scale);
        var region = CreateRoundRectRgn(0, 0, rect.Right - rect.Left + 1, rect.Bottom - rect.Top + 1, diameter, diameter);
        if (SetWindowRgn(hwnd, region, true) == 0)
        {
            DeleteObject(region);
        }
    }
}
