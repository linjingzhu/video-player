using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using VideoPlayer.Core.Clip;
using VideoPlayer.Core.Shell;

namespace VideoPlayer.App;

/// <summary>
/// Stacking order of the player and its floating panels.
/// A WPF popup is created as a topmost window, so the controller, title bar and playlist stayed above every other app while the
/// player itself went behind them. Each popup is made an ordinary window when it opens: it is owned by the player, so it stays
/// directly above the player and goes behind another app together with it. With 항상 위 (T) the player and its panels are
/// topmost together.
/// </summary>
public partial class MainWindow
{
    [DllImport("user32.dll", EntryPoint = "SetWindowPos")]
    private static extern bool SetPopupZOrder(IntPtr hWnd, IntPtr insertAfter, int x, int y, int cx, int cy, uint flags);

    private static readonly IntPtr HwndTopmost = new(-1);
    private static readonly IntPtr HwndNoTopmost = new(-2);
    private const uint SwpNoSizeMoveActivate = 0x0001 | 0x0002 | 0x0010; // SWP_NOSIZE | SWP_NOMOVE | SWP_NOACTIVATE

    private void InitTopmost()
    {
        foreach (var popup in StackedPopups())
        {
            var captured = popup;
            captured.Opened += (_, _) => ApplyPopupZOrder(captured);
        }

        Topmost = _session.AlwaysOnTop;
    }

    private Popup[] StackedPopups() => [.. DpiFollowPopups(), QuickMenuPopup];

    private void ApplyPopupZOrder(Popup popup)
    {
        if (popup.Child is not { } child || PresentationSource.FromVisual(child) is not HwndSource source)
        {
            return;
        }

        SetPopupZOrder(source.Handle, Topmost ? HwndTopmost : HwndNoTopmost, 0, 0, 0, 0, SwpNoSizeMoveActivate);
    }

    private void AlwaysOnTop_Click(object sender, RoutedEventArgs e) => ToggleAlwaysOnTop();

    private void ToggleAlwaysOnTop()
    {
        _session.AlwaysOnTop = !_session.AlwaysOnTop;
        Topmost = _session.AlwaysOnTop;
        foreach (var popup in StackedPopups())
        {
            if (popup.IsOpen)
            {
                ApplyPopupZOrder(popup);
            }
        }

        _session.Shell.ClipBanner.Show(ClipBannerKind.Info, _session.AlwaysOnTop ? UiCopy.AlwaysOnTopOn : UiCopy.AlwaysOnTopOff);
        RefreshShell();
    }
}
