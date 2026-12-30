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

    // dxgi.h. In a function table the 3 methods of IUnknown and the 4 of IDXGIObject come first, then the object's own.
    private const int EnumAdapters1Slot = 12;
    private const int GetDescSlot = 8;
    // DXGI_ADAPTER_DESC begins with the name, 128 letters of two bytes, and the vendor follows.
    private const int AdapterVendorOffset = 256;
    private const int AdapterDescriptionSize = 304;
    private static readonly Guid DxgiFactory1Id = new("770AAE78-F26F-4DBA-A829-253C83D1B387");

    /// <summary>The PCI vendor of the adapter that draws the desktop, or 0 when Windows does not say. Asked once, when the controller first opens, so the start does not wait for it.</summary>
    private static readonly Lazy<uint> DesktopAdapterVendor = new(ReadDesktopAdapterVendor);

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
        // The bar of fullscreen is the docked one, opaque and square from edge to edge.
        var panel = popup == FullscreenTransportPopup && _compactTransport;
        var round = panel ? DwmRoundCorners : DwmDoNotRound;
        var rounds = DwmSetWindowAttribute(hwnd, DwmWindowCornerPreference, ref round, sizeof(int)) == 0;
        if (panel)
        {
            _transportIsGlass = FloatingTransport.UsesGlass(rounds, SystemParameters.IsRemoteSession, RenderCapability.Tier >> 16, DesktopAdapterVendor.Value) && EnableAcrylic(hwnd);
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

    private static uint ReadDesktopAdapterVendor()
    {
        var factory = IntPtr.Zero;
        var adapter = IntPtr.Zero;
        var description = Marshal.AllocHGlobal(AdapterDescriptionSize);
        try
        {
            // Adapter 0 is the one with the main screen.
            return CreateDXGIFactory1(in DxgiFactory1Id, out factory) >= 0
                && ComMethod<EnumAdapters1>(factory, EnumAdapters1Slot)(factory, 0, out adapter) >= 0
                && ComMethod<GetAdapterDescription>(adapter, GetDescSlot)(adapter, description) >= 0
                    ? (uint)Marshal.ReadInt32(description, AdapterVendorOffset)
                    : 0;
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
        {
            return 0;
        }
        finally
        {
            if (adapter != IntPtr.Zero)
            {
                Marshal.Release(adapter);
            }

            if (factory != IntPtr.Zero)
            {
                Marshal.Release(factory);
            }

            Marshal.FreeHGlobal(description);
        }
    }

    private static T ComMethod<T>(IntPtr instance, int slot) where T : Delegate
        => Marshal.GetDelegateForFunctionPointer<T>(Marshal.ReadIntPtr(Marshal.ReadIntPtr(instance), slot * IntPtr.Size));

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int EnumAdapters1(IntPtr factory, uint index, out IntPtr adapter);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int GetAdapterDescription(IntPtr adapter, IntPtr description);

    [DllImport("dxgi.dll", ExactSpelling = true)]
    private static extern int CreateDXGIFactory1(in Guid id, out IntPtr factory);
}
