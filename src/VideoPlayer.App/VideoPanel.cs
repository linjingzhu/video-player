using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;

namespace VideoPlayer.App;

/// <summary>
/// A panel over the video that is a child window of the player, not a popup. Windows moves it with the player, so it cannot
/// lag behind while the window is dragged, it has the player's scale on every monitor and it is cut by the player's rounded
/// corners. The native video is a child window too, and this one stands above it; WPF content of the player's own surface
/// would be painted over by the video.
/// It is used like a popup: <see cref="Child"/>, <see cref="IsOpen"/> and an offset from <see cref="Origin"/>. Without a
/// <see cref="Width"/> it is as large as what it holds. The content stays a logical child, so keys, resources and inherited
/// values reach it as they do a popup's.
/// </summary>
[ContentProperty(nameof(Child))]
public sealed class VideoPanel : FrameworkElement
{
    private const int WsChild = 0x40000000;
    private const int WsClipSiblings = 0x04000000;
    private const uint SwpNoSize = 0x0001;
    private const uint SwpNoMove = 0x0002;
    private const uint SwpNoZOrder = 0x0004;
    private const uint SwpNoActivate = 0x0010;
    private const uint SwpShowWindow = 0x0040;
    private const uint SwpHideWindow = 0x0080;

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);

    [DllImport("user32.dll")]
    private static extern IntPtr GetFocus();

    [DllImport("user32.dll")]
    private static extern IntPtr SetFocus(IntPtr window);

    private readonly Root _root;
    private HwndSource? _source;
    private bool _open;
    private bool _shown;
    private double _x;
    private double _y;
    private double _width = double.NaN;

    public VideoPanel()
    {
        _root = new Root(this);
        KeyboardNavigation.SetTabNavigation(_root, KeyboardNavigationMode.Cycle);
        KeyboardNavigation.SetControlTabNavigation(_root, KeyboardNavigationMode.Cycle);
        KeyboardNavigation.SetDirectionalNavigation(_root, KeyboardNavigationMode.Cycle);
        AddLogicalChild(_root);
    }

    public event EventHandler? Opened;

    public event EventHandler? Closed;

    /// <summary>The element the offsets are counted from.</summary>
    public FrameworkElement? Origin { get; set; }

    public UIElement? Child
    {
        get => _root.Child;
        set
        {
            _root.Child = value;
            Refresh();
        }
    }

    public bool IsOpen
    {
        get => _open;
        set
        {
            if (_open == value)
            {
                return;
            }

            _open = value;
            Refresh();
            (value ? Opened : Closed)?.Invoke(this, EventArgs.Empty);
        }
    }

    public new double Width
    {
        get => _width;
        set => Set(ref _width, value);
    }

    public double HorizontalOffset
    {
        get => _x;
        set => Set(ref _x, value);
    }

    public double VerticalOffset
    {
        get => _y;
        set => Set(ref _y, value);
    }

    protected override System.Collections.IEnumerator LogicalChildren => new[] { _root }.GetEnumerator();

    private void Set(ref double field, double value)
    {
        if (!field.Equals(value))
        {
            field = value;
            Refresh();
        }
    }

    /// <summary>Places the window again: the offsets may be the same while the origin or the scale has moved.</summary>
    public void Refresh()
    {
        var player = Window.GetWindow(this);
        if (!_open || Child is null || Origin is null || player is null || !Origin.IsDescendantOf(player))
        {
            Hide();
            return;
        }

        if (_source is null && !Create(player))
        {
            return;
        }

        _root.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        var size = _root.DesiredSize;
        var width = double.IsNaN(_width) ? size.Width : _width;
        if (width <= 0 || size.Height <= 0)
        {
            Hide();
            return;
        }

        var dpi = VisualTreeHelper.GetDpi(player).DpiScaleX;
        var at = Origin.TranslatePoint(new Point(_x, _y), player);
        // It comes to the top, above the video's window, when it appears; after that the panels keep their order.
        SetWindowPos(_source!.Handle, IntPtr.Zero, (int)Math.Round(at.X * dpi), (int)Math.Round(at.Y * dpi),
            (int)Math.Ceiling(width * dpi), (int)Math.Ceiling(size.Height * dpi),
            SwpNoActivate | SwpShowWindow | (_shown ? SwpNoZOrder : 0));
        _shown = true;
    }

    private bool Create(Window player)
    {
        var parent = new WindowInteropHelper(player).Handle;
        if (parent == IntPtr.Zero)
        {
            return false;
        }

        _source = new HwndSource(new HwndSourceParameters("panel over the video")
        {
            ParentWindow = parent,
            WindowStyle = WsChild | WsClipSiblings,
            UsesPerPixelTransparency = true,
            Width = 1,
            Height = 1,
        });
        _source.RootVisual = _root;
        player.Closed += (_, _) => _source.Dispose();
        return true;
    }

    private void Hide()
    {
        if (_source is null || _source.IsDisposed || !_shown)
        {
            return;
        }

        // A hidden window must not keep the keys.
        var hadFocus = GetFocus() == _source.Handle;
        SetWindowPos(_source.Handle, IntPtr.Zero, 0, 0, 0, 0, SwpNoSize | SwpNoMove | SwpNoZOrder | SwpNoActivate | SwpHideWindow);
        _shown = false;
        if (hadFocus && Window.GetWindow(this) is { } player)
        {
            SetFocus(new WindowInteropHelper(player).Handle);
        }
    }

    // Measures what it holds without limit and gives it that size, whatever size the window has at the moment.
    private sealed class Root(VideoPanel owner) : Decorator
    {
        private Size _last;

        protected override Size MeasureOverride(Size constraint)
        {
            var width = double.IsNaN(owner._width) ? double.PositiveInfinity : owner._width;
            var size = base.MeasureOverride(new Size(width, double.PositiveInfinity));
            if (Math.Abs(size.Width - _last.Width) > 0.5 || Math.Abs(size.Height - _last.Height) > 0.5)
            {
                _last = size;
                Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(owner.Refresh));
            }

            return size;
        }

        protected override Size ArrangeOverride(Size arrangeSize)
        {
            if (Child is { } child)
            {
                var width = double.IsNaN(owner._width) ? child.DesiredSize.Width : owner._width;
                child.Arrange(new Rect(0, 0, width, child.DesiredSize.Height));
            }

            return arrangeSize;
        }
    }
}
