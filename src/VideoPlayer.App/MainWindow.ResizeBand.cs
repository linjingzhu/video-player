using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Media;

namespace VideoPlayer.App;

/// <summary>
/// The picture reaches the edges of the window. The native video panel would keep the mouse there, so within the resize border
/// it and the windows that hold it let the pointer through to the window, where WindowChrome takes it as the frame.
/// </summary>
public partial class MainWindow
{
    private readonly Dictionary<IntPtr, ResizeBand> _resizeBands = [];

    private void InitResizeBand()
    {
        _engine.Host.HandleCreated += (_, _) => Dispatcher.BeginInvoke(new Action(AttachResizeBand));
        ContentRendered += (_, _) => AttachResizeBand();
        PlayerHost.IsVisibleChanged += (_, _) => Dispatcher.BeginInvoke(new Action(AttachResizeBand));
    }

    private void AttachResizeBand()
    {
        var window = new WindowInteropHelper(this).Handle;
        if (window == IntPtr.Zero || !_engine.Host.IsHandleCreated)
        {
            return;
        }

        for (var child = _engine.Host.Handle; child != IntPtr.Zero && child != window; child = GetParent(child))
        {
            if (!_resizeBands.TryGetValue(child, out var band) || band.Handle != child)
            {
                _resizeBands[child] = new ResizeBand(this, child);
            }
        }
    }

    private bool IsOnResizeBorder(IntPtr point)
    {
        if (!CanDragWindow || !GetWindowRect(new WindowInteropHelper(this).Handle, out var rect))
        {
            return false;
        }

        // Screen pixels, signed: a monitor to the left of or above the main one has negative ones.
        var x = unchecked((short)point.ToInt64());
        var y = unchecked((short)(point.ToInt64() >> 16));
        var edge = ResizeEdge * VisualTreeHelper.GetDpi(this).DpiScaleX;
        return x < rect.Left + edge || x >= rect.Right - edge || y < rect.Top + edge || y >= rect.Bottom - edge;
    }

    private sealed class ResizeBand : System.Windows.Forms.NativeWindow
    {
        private const int WmNcHitTest = 0x0084;
        private const int HtTransparent = -1;
        private readonly MainWindow _owner;

        public ResizeBand(MainWindow owner, IntPtr handle)
        {
            _owner = owner;
            AssignHandle(handle);
        }

        protected override void WndProc(ref System.Windows.Forms.Message m)
        {
            if (m.Msg == WmNcHitTest && _owner.IsOnResizeBorder(m.LParam))
            {
                m.Result = HtTransparent;
                return;
            }

            base.WndProc(ref m);
        }
    }

    [DllImport("user32.dll")]
    private static extern IntPtr GetParent(IntPtr hwnd);
}
