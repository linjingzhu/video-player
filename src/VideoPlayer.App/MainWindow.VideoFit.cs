using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using VideoPlayer.Core.Library;
using VideoPlayer.Core.Playback;
using VideoPlayer.Core.Shell;

namespace VideoPlayer.App;

// The window takes the picture's shape: when a video opens, turns or gets another aspect ratio, and while an edge is dragged.
public partial class MainWindow
{
    private const int WmSizing = 0x0214;
    private const int WmExitSizeMove = 0x0232;

    private double _emptyMinWidth;
    private double _emptyMinHeight;
    private double _fittedAspect;
    private double _seenAspect;
    // The height the person chose. A very wide or tall video changes the window's height, and the next one starts from this again.
    private double _chosenHeight;
    private bool _edgeDragged;

    private void InitVideoFit()
    {
        _emptyMinWidth = MinWidth;
        _emptyMinHeight = MinHeight;
        SourceInitialized += (_, _) => HwndSource.FromHwnd(new WindowInteropHelper(this).Handle)?.AddHook(VideoFitHook);
    }

    /// <summary>The picture's shape when the window should have it, or 0: the two filling modes have no bars, and a maximized window keeps the screen's shape.</summary>
    private double WindowAspect
        => CanDragWindow && _session.Shell.IsImmersive && FitModes.Normalize(_session.FitMode) == FitModes.Contain
           && _engine.VideoWidth > 0 && _engine.VideoHeight > 0
            ? _engine.VideoWidth / _engine.VideoHeight
            : 0;

    // A minimum larger than the screen would push the control bar behind the taskbar, and no edge could be dragged to bring it back.
    private void LimitMinimumSize(WindowBounds work)
    {
        // The docked bar and the series page need the full minimum; over a video there is only the compact controller.
        MinWidth = Math.Min(work.Width, _session.Shell.IsImmersive ? WindowFit.MinVideoWidth * Ui : _emptyMinWidth);
        MinHeight = Math.Min(work.Height, _emptyMinHeight);
    }

    private void FitWindowToVideo()
    {
        var work = WorkArea();
        LimitMinimumSize(work);
        if (WindowState == WindowState.Minimized)
        {
            return;
        }

        var aspect = WindowAspect;
        var settled = aspect == _seenAspect;
        _seenAspect = aspect;
        if (aspect == 0)
        {
            // Between two videos the size is not known for a moment; only leaving the windowed picture makes the window fit again.
            if (!CanDragWindow || !_session.Shell.IsImmersive)
            {
                _fittedAspect = 0;
            }

            return;
        }

        // The rotation arrives after the size: wait one tick, so a video filmed upright does not resize the window twice.
        if (!settled || Math.Abs(aspect - _fittedAspect) < 0.001)
        {
            return;
        }

        _fittedAspect = aspect;
        if (_chosenHeight <= 0)
        {
            _chosenHeight = ActualHeight;
        }

        var (width, height) = WindowFit.Size(aspect, _chosenHeight, ResizeEdge * 2, MinWidth, MinHeight, work.Width, work.Height);
        if (Math.Abs(width - ActualWidth) < 1 && Math.Abs(height - ActualHeight) < 1)
        {
            return;
        }

        var left = WindowFit.Place(Left, ActualWidth, width, work.X, work.X + work.Width);
        var top = height == ActualHeight ? Top : WindowFit.Place(Top, ActualHeight, height, work.Y, work.Y + work.Height);
        Width = width;
        Height = height;
        Left = left;
        Top = top;
    }

    private IntPtr VideoFitHook(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (message == WmSizing)
        {
            _edgeDragged = true;
            if (WindowAspect is > 0 and var aspect && Enum.IsDefined((SizingEdge)(int)wParam))
            {
                var dpi = VisualTreeHelper.GetDpi(this).DpiScaleX;
                var rect = Marshal.PtrToStructure<NativeRect>(lParam);
                var kept = WindowFit.Drag(
                    new SizingRect(rect.Left, rect.Top, rect.Right, rect.Bottom),
                    (SizingEdge)(int)wParam, aspect, ResizeEdge * 2 * dpi, MinWidth * dpi, MinHeight * dpi);
                Marshal.StructureToPtr(new NativeRect { Left = kept.Left, Top = kept.Top, Right = kept.Right, Bottom = kept.Bottom }, lParam, false);
                handled = true;
                return 1;
            }
        }
        else if (message == WmExitSizeMove && _edgeDragged)
        {
            _edgeDragged = false;
            _chosenHeight = ActualHeight;
        }

        return IntPtr.Zero;
    }
}
