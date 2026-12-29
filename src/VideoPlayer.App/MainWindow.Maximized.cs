using System.Windows;
using System.Windows.Interop;

namespace VideoPlayer.App;

/// <summary>
/// Windows makes a maximized window larger than the screen by the width of its resize frame. This window draws into that frame itself,
/// so half of the ✕ and a strip of the picture were off the screen. The content is moved in by what hangs over; everything that is
/// placed over the window counts from <c>PlayerRoot</c>, which is the visible part.
/// </summary>
public partial class MainWindow
{
    private void InitMaximizedInset()
    {
        StateChanged += (_, _) => InsetMaximized();
        SizeChanged += (_, _) => InsetMaximized();
        LocationChanged += (_, _) => InsetMaximized();
    }

    private void InsetMaximized()
    {
        var inset = default(Thickness);
        // Fullscreen has no frame, and it covers the taskbar on purpose.
        if (WindowState == WindowState.Maximized && WindowStyle != WindowStyle.None
            && PresentationSource.FromVisual(this) is HwndSource source && GetWindowRect(source.Handle, out var window))
        {
            var work = System.Windows.Forms.Screen.FromHandle(source.Handle).WorkingArea;
            var scale = source.CompositionTarget?.TransformToDevice.M11 ?? 1;
            double Over(int pixels) => Math.Max(0, pixels) / scale;
            inset = new Thickness(
                Over(work.Left - window.Left), Over(work.Top - window.Top),
                Over(window.Right - work.Right), Over(window.Bottom - work.Bottom));
        }

        if (PlayerRoot.Margin != inset)
        {
            PlayerRoot.Margin = inset;
        }
    }
}
