using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shell;
using System.Windows.Threading;
using VideoPlayer.Core.Playback;
using VideoPlayer.Core.Shell;

namespace VideoPlayer.App;

/// <summary>
/// QuickTime-style chrome: with media loaded the title bar and transport leave the layout and float over the
/// video as translucent, compact panels. They appear while the pointer moves (or the video is paused) and
/// disappear again after <see cref="SeriesOn.FullscreenIdleHideSeconds"/> seconds of stillness.
/// Fullscreen has no title bar, and its transport is the whole bar along the bottom edge; it comes and goes the same way,
/// over a picture that always has the whole screen.
/// Popups have their own HWND, so they also draw above the native mpv window.
/// </summary>
public partial class MainWindow
{
    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out NativePoint point);

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint
    {
        public int X, Y;
    }

    private const double FloatingGap = 8;
    private const double CaptionHeight = 24;

    /// <summary>Height of the strip at the top of the window where the pointer brings the title bar up while a video plays: the bar itself and a little below it, so the bar does not flicker at its lower edge.</summary>
    private const double TitleHoverZone = CaptionHeight * Ui + FloatingGap;

    private bool _pointerInTopZone;

    /// <summary>A click on the picture brings the title bar up with the controller for the same idle time; it then follows the usual hide rules.</summary>
    private DateTimeOffset _captionClickUntil = DateTimeOffset.MinValue;

    private bool CaptionShownByClick => DateTimeOffset.UtcNow < _captionClickUntil;
    private bool _captionInPopup;

    /// <summary>The bar is the small controller of the window now, not the whole one.</summary>
    private bool _compactTransport;
    private NativePoint _lastCursor;
    private List<UIElement>? _fullOnlyItems;

    private List<UIElement> FullOnlyItems => _fullOnlyItems ??= CollectFullOnly(TransportBar);

    private static List<UIElement> CollectFullOnly(DependencyObject root)
    {
        var found = new List<UIElement>();
        foreach (var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
        {
            if (child is FrameworkElement { Tag: "FullOnly" } element)
            {
                found.Add(element);
            }
            else if (child is FrameworkElement { Tag: not "FullOnly" })
            {
                found.AddRange(CollectFullOnly(child));
            }
        }

        return found;
    }

    /// <summary>The pointer over the native video host raises no WPF mouse events, so poll the cursor instead.</summary>
    private void TrackPointerActivity()
    {
        // A press that brings the window to the front or closes a menu has done that before it reaches the picture; how it was just before tells.
        _pressHasOtherWork = !IsActive || SharedMenusAreOpen || QuickMenuIsUp;
        if (!GetCursorPos(out var cursor))
        {
            return;
        }

        var moved = cursor.X != _lastCursor.X || cursor.Y != _lastCursor.Y;
        _lastCursor = cursor;
        _pointerInTopZone = false;
        if (PresentationSource.FromVisual(this) is null || WindowState == WindowState.Minimized || !CursorOverThisApp(cursor))
        {
            return;
        }

        var local = PlayerRoot.PointFromScreen(new Point(cursor.X, cursor.Y));
        var inside = local.X >= 0 && local.Y >= 0 && local.X <= PlayerRoot.ActualWidth && local.Y <= PlayerRoot.ActualHeight;
        _pointerInTopZone = inside && local.Y <= TitleHoverZone;
        // IsMouseOver stays true during a drag that leaves the bar; the real pointer counts where WPF has not heard of it yet.
        var overChrome = (_transportInPopup && (TransportBar.IsMouseOver || PointerIsOn(TransportBar, cursor))) || (_captionInPopup && CaptionBar.IsMouseOver);
        if ((moved && inside) || overChrome)
        {
            _session.NoteActivity(DateTimeOffset.UtcNow);
        }
    }

    private void ApplyChromeVisibility()
    {
        var shell = _session.Shell;
        var overPicture = shell.ControlsOverPicture;
        var floating = shell.IsImmersive;
        // Keyboard focus inside the controller keeps it on screen: hiding it would drop the focus.
        var show = !overPicture || shell.ChromeVisible || FloatingChromeHasKeyboardFocus() || SharedMenusAreOpen;
        var keyboardOn = TransportBar.IsKeyboardFocusWithin ? Keyboard.FocusedElement as UIElement : null;
        var wasInPopup = _transportInPopup;

        // Transport: docked bar <-> popup over the picture.
        if (overPicture && !_transportInPopup)
        {
            PlayerRoot.Children.Remove(TransportBar);
            FullscreenTransportPopup.Child = TransportBar;
            _transportInPopup = true;
        }
        else if (!overPicture && _transportInPopup)
        {
            FullscreenTransportPopup.IsOpen = false;
            FullscreenTransportPopup.Child = null;
            PlayerRoot.Children.Add(TransportBar);
            _transportInPopup = false;
        }

        if (wasInPopup != _transportInPopup || _compactTransport != floating)
        {
            // The small rounded controller and the whole bar are two sizes and two kinds of window, and a window gets both when it opens.
            FullscreenTransportPopup.IsOpen = false;
            _compactTransport = floating;
            FocusAgain(keyboardOn);
        }

        // Caption: docked bar <-> floating pill. Fullscreen has no caption at all.
        var captionFloats = floating && !_fullscreen;
        if (captionFloats && !_captionInPopup)
        {
            MainDock.Children.Remove(CaptionBar);
            CaptionPopup.Child = CaptionBar;
            _captionInPopup = true;
        }
        else if (!captionFloats && _captionInPopup)
        {
            CaptionPopup.IsOpen = false;
            CaptionPopup.Child = null;
            MainDock.Children.Insert(0, CaptionBar);
            _captionInPopup = false;
        }

        foreach (var item in FullOnlyItems)
        {
            item.Visibility = floating ? Visibility.Collapsed : Visibility.Visible;
        }

        // The compact controller has to hold every button even with the speed and the YouTube download button showing.
        VolumeSlider.Width = floating ? SeriesOn.FloatingVolumeWidthPx : SeriesOn.DockedVolumeWidthPx;

        TransportBar.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        // Glass brings its own dark tint; without it the panel paints a nearly solid fill itself.
        TransportBar.Background = (Brush)FindResource(!floating ? "SeriesOnTransportBrush"
            : _transportIsGlass ? "SeriesOnFullscreenTransportBrush" : "SeriesOnSolidTransportBrush");
        TransportBar.CornerRadius = new CornerRadius(floating ? PanelRadius : 0);
        TransportBar.BorderThickness = floating ? new Thickness(1) : new Thickness(0, 1, 0, 0);
        TransportBar.BorderBrush = (Brush)FindResource(floating ? "FloatingEdgeBrush" : "SeriesOnDividerBrush");
        TransportBar.Margin = new Thickness(0, 0, 0, 0);

        PlaceFloatingTransport();
        FullscreenTransportPopup.IsOpen = overPicture && show && (IsActive || SharedMenusAreOpen);

        if (captionFloats)
        {
            // The quick menu hangs under the title bar and gives focus back to its button, so the bar stays while the menu is up.
            CaptionBar.Visibility = Visibility.Visible; // fullscreen collapsed it; a floating caption must come back visible
            // Looks exactly like the docked title bar (same fill, divider and centered title); only where it lives differs.
            CaptionBar.Background = (Brush)FindResource("SeriesOnChromeBrush");
            CaptionBar.CornerRadius = CaptionCornerRadius;
            CaptionBar.BorderThickness = new Thickness(0, 0, 0, 1);
            CaptionBar.BorderBrush = (Brush)FindResource("SeriesOnDividerBrush");
            PlaceFloatingCaption();
            CaptionTitleHost.HorizontalAlignment = HorizontalAlignment.Center;
            CaptionTitleHost.Margin = new Thickness(156, 0, 156, 0);
            // The header stays out of the way while playing; it appears when playback is paused or the pointer is at the top of the window.
            CaptionPopup.IsOpen = (IsActive || SharedMenusAreOpen) && ((show && shell.IsPaused) || _pointerInTopZone || (show && CaptionShownByClick) || QuickMenuIsUp);
        }
        else
        {
            CaptionBar.Background = (Brush)FindResource("SeriesOnChromeBrush");
            CaptionBar.CornerRadius = CaptionCornerRadius;
            CaptionBar.BorderThickness = new Thickness(0, 0, 0, 1);
            CaptionBar.BorderBrush = (Brush)FindResource("SeriesOnDividerBrush");
            CaptionBar.Visibility = _fullscreen ? Visibility.Collapsed : Visibility.Visible;
            CaptionTitleHost.HorizontalAlignment = HorizontalAlignment.Center;
            CaptionTitleHost.Margin = new Thickness(156, 0, 156, 0);
        }

        // A hidden caption must not leave an invisible drag strip over the video.
        if (WindowChrome.GetWindowChrome(this) is { } chrome)
        {
            // Counted from the edge of the window, which hangs over the screen while maximized.
            chrome.CaptionHeight = captionFloats ? 0 : (CaptionHeight * Ui) + PlayerRoot.Margin.Top;
        }

        if (overPicture)
        {
            TransportDockSlot.Height = 0;
            TransportDockSlot.Visibility = Visibility.Collapsed;
        }
        else
        {
            TransportDockSlot.Height = SeriesOn.TransportHeightPx * Ui;
            TransportDockSlot.Visibility = Visibility.Visible;
        }

        ApplyStageEdgeInset();
        PlaceFloatingTransport();
        ApplySidebar();
        RestPointer();
    }

    /// <summary>From the bottom edge of the picture to the top of the controls that lie over it, shown or not: what stands in the lower part of the picture stays above this.</summary>
    private double ControlsReach
        => !_transportInPopup ? 0 : _compactTransport ? FloatingTransport.Reach(Ui) : SeriesOn.TransportHeightPx * Ui;

    /// <summary>Compact and centred at the bottom of the window; in fullscreen from edge to edge. Of a window that hangs over an edge
    /// of the screen only the part on the screen counts: WPF would push the popup back there on its own, away from the picture.</summary>
    private void PlaceFloatingTransport()
    {
        if (!_transportInPopup)
        {
            return;
        }

        var seen = PictureOnScreen();
        var width = _compactTransport ? FloatingTransport.Width(seen.Width, Ui) : seen.Width;
        FullscreenTransportPopup.Width = width;
        FullscreenTransportPopup.HorizontalOffset = seen.Left + ((seen.Width - width) / 2);
        FullscreenTransportPopup.VerticalOffset = seen.Top + Math.Max(0, seen.Height - ControlsReach);
    }

    /// <summary>The full width of the picture that can be seen, flush with its top edge.</summary>
    private void PlaceFloatingCaption()
    {
        if (!_captionInPopup)
        {
            return;
        }

        var seen = PictureOnScreen();
        CaptionPopup.Width = seen.Width;
        CaptionPopup.HorizontalOffset = seen.Left;
        CaptionPopup.VerticalOffset = seen.Top;
    }

    /// <summary>The part of <c>PlayerRoot</c> that is on its monitor, in its own units. The taskbar lies over the popup of a window, so in a
    /// window the monitor ends at the taskbar; fullscreen covers it.</summary>
    private ScreenArea PictureOnScreen()
    {
        var whole = new ScreenArea(0, 0, PlayerRoot.ActualWidth, PlayerRoot.ActualHeight);
        if (PresentationSource.FromVisual(PlayerRoot) is null || WindowState == WindowState.Minimized)
        {
            return whole;
        }

        // Compared in device pixels, where monitors of different scales share one coordinate system.
        var from = PlayerRoot.PointToScreen(new Point(0, 0));
        var to = PlayerRoot.PointToScreen(new Point(whole.Width, whole.Height));
        var monitors = System.Windows.Forms.Screen.AllScreens
            .Select(screen => _fullscreen ? screen.Bounds : screen.WorkingArea)
            .Select(area => new ScreenArea(area.X, area.Y, area.Width, area.Height));
        return FloatingTransport.VisiblePart(new ScreenArea(from.X, from.Y, to.X - from.X, to.Y - from.Y), monitors, whole.Width, whole.Height);
    }

    /// <summary>The floating caption sits in a popup, so the window caption no longer drags it.</summary>
    private void CaptionBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (!_captionInPopup || e.OriginalSource is not DependencyObject source || FindParent<Button>(source) is not null)
        {
            return;
        }

        if (e.ClickCount == 2)
        {
            WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
            return;
        }

        if (WindowState == WindowState.Normal)
        {
            TryDragMove();
        }
        else if (WindowState == WindowState.Maximized)
        {
            // Pulled down by its title bar a maximized window comes loose, as every window does. DragMove refuses that; Windows' own move loop does it.
            ReleaseCapture();
            SendMessage(new System.Windows.Interop.WindowInteropHelper(this).Handle, WmNcLButtonDown, (IntPtr)HtCaption, IntPtr.Zero);
        }
    }

    private static T? FindParent<T>(DependencyObject child) where T : DependencyObject
    {
        for (var node = child; node is not null; node = node is Visual or System.Windows.Media.Media3D.Visual3D
                     ? VisualTreeHelper.GetParent(node)
                     : LogicalTreeHelper.GetParent(node))
        {
            if (node is T match)
            {
                return match;
            }
        }

        return null;
    }
}

/// <summary>Window move by dragging the picture, and an inset that leaves the resize edge to WindowChrome.</summary>
public partial class MainWindow
{
    [DllImport("user32.dll")]
    private static extern bool ReleaseCapture();

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

    private const int WmNcLButtonDown = 0x00A1;
    private const int HtCaption = 2;

    /// <summary>Width of the strip around the picture that belongs to the window frame (matches WindowChrome).</summary>
    private const double ResizeEdge = 6;

    private System.Drawing.Point? _hostPressOrigin;
    private Point? _stagePressOrigin;

    private bool CanDragWindow => !_fullscreen && WindowState == WindowState.Normal;

    private void InitStageDrag()
    {
        _pictureClick.Tick += (_, _) => PlayPauseFromPicture();
        // The native mpv panel raises WinForms events, not WPF ones, so it gets its own handlers.
        _engine.Host.MouseDown += (_, e) =>
        {
            WakePointer();
            _hostPressOrigin = e.Button == System.Windows.Forms.MouseButtons.Left ? e.Location : null;
            if (e.Button == System.Windows.Forms.MouseButtons.Left)
            {
                if (e.Clicks == 1)
                {
                    BeginPictureClick();
                }
                else
                {
                    DropPictureClick(); // the second press of a double click: that is fullscreen and nothing else
                }

                Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (CloseSheetFromPictureClick())
                    {
                        DropPictureClick();
                    }

                    if (_session.Shell.ControlsOverPicture)
                    {
                        if (!_fullscreen)
                        {
                            _captionClickUntil = DateTimeOffset.UtcNow.AddSeconds(SeriesOn.FullscreenIdleHideSeconds);
                        }

                        _session.NoteActivity(DateTimeOffset.UtcNow);
                        ApplyChromeVisibility();
                    }
                }));
            }
        };
        _engine.Host.MouseUp += (_, e) =>
        {
            _hostPressOrigin = null;
            if (e.Button == System.Windows.Forms.MouseButtons.Left)
            {
                FinishPictureClick();
            }
        };
        _engine.Host.MouseMove += (_, e) =>
        {
            FollowPointer();
            if (_hostPressOrigin is not { } origin || e.Button != System.Windows.Forms.MouseButtons.Left)
            {
                return;
            }

            var threshold = System.Windows.Forms.SystemInformation.DragSize;
            if (Math.Abs(e.X - origin.X) < threshold.Width && Math.Abs(e.Y - origin.Y) < threshold.Height)
            {
                return;
            }

            _hostPressOrigin = null;
            DropPictureClick();
            if (CanDragWindow)
            {
                // Hand the drag to the system move loop; a plain click or double-click never gets here.
                ReleaseCapture();
                SendMessage(new System.Windows.Interop.WindowInteropHelper(this).Handle, WmNcLButtonDown, (IntPtr)HtCaption, IntPtr.Zero);
            }
        };

        VideoHostBorder.PreviewMouseLeftButtonDown += (_, e) => _stagePressOrigin = e.GetPosition(this);
        VideoHostBorder.PreviewMouseLeftButtonUp += (_, _) =>
        {
            _stagePressOrigin = null;
            FinishPictureClick();
        };
        VideoHostBorder.MouseMove += (_, e) =>
        {
            if (_stagePressOrigin is not { } origin || e.LeftButton != MouseButtonState.Pressed)
            {
                return;
            }

            var now = e.GetPosition(this);
            if (Math.Abs(now.X - origin.X) < SystemParameters.MinimumHorizontalDragDistance
                && Math.Abs(now.Y - origin.Y) < SystemParameters.MinimumVerticalDragDistance)
            {
                return;
            }

            _stagePressOrigin = null;
            DropPictureClick();
            if (CanDragWindow)
            {
                TryDragMove();
            }
        };
    }

    /// <summary>
    /// The native video panel would swallow the mouse at the window edge, so keep a thin strip of WPF
    /// surface around it; WindowChrome turns that strip into the resize border. Fullscreen/maximized: no strip.
    /// </summary>
    private void ApplyStageEdgeInset()
        => VideoHostBorder.Padding = new Thickness(CanDragWindow && !_session.Shell.StageEmpty ? ResizeEdge : 0);
}

public partial class MainWindow
{
    [DllImport("user32.dll")]
    private static extern IntPtr WindowFromPoint(NativePoint point);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

    /// <summary>Another app covering the window must not keep this one's chrome awake.</summary>
    private static bool CursorOverThisApp(NativePoint cursor)
    {
        var hwnd = WindowFromPoint(cursor);
        return hwnd != IntPtr.Zero
               && GetWindowThreadProcessId(hwnd, out var pid) != 0
               && pid == (uint)Environment.ProcessId;
    }

    /// <summary>Is the real pointer on this element? Holds where WPF does not know yet: it only learns of the pointer from a mouse message, and a popup that opens under a resting pointer may get none.</summary>
    private static bool PointerIsOn(FrameworkElement element, NativePoint cursor)
    {
        if (!element.IsVisible || PresentationSource.FromVisual(element) is not HwndSource source || WindowFromPoint(cursor) != source.Handle)
        {
            return false;
        }

        var local = element.PointFromScreen(new Point(cursor.X, cursor.Y));
        return local.X >= 0 && local.Y >= 0 && local.X <= element.ActualWidth && local.Y <= element.ActualHeight;
    }

    private void InitChromeRefreshHooks()
    {
        InitOverlayPopups();
        InitGlassPopups();
        InitMaximizedInset();
        InitToolTipsInPopups();
        // Popups are gated on IsActive; refresh at once instead of waiting for the next tick.
        Activated += (_, _) => { ReadEditedSubtitleAgain(); ApplyChromeVisibility(); ApplySidebar(); UpdateOverlayPopup(); TakeKeyboardBack(); };
        Deactivated += (_, _) => { KeepKeyboardPlace(); ApplyChromeVisibility();UpdateOverlayPopup(); };
        StateChanged += (_, _) => { ApplyStageEdgeInset(); UpdateOverlayPopup(); };
        // Fullscreen, maximize and resize change the picture area; the overlay window follows at once, not on the next tick.
        VideoHostBorder.SizeChanged += (_, _) => { PlaceFloatingTransport(); UpdateOverlayPopup(); };
        // The floating panels are placed from the window size and position: lay them out again the moment either changes.
        PlayerRoot.SizeChanged += (_, _) => { ApplyChromeVisibility(); ApplySidebar(); UpdateOverlayPopup(); };
        LocationChanged += (_, _) => FollowWindowMove();
    }
}

// A click on the picture plays or pauses, and the pointer leaves a playing picture it only rests on.
public partial class MainWindow
{
    [DllImport("user32.dll")]
    private static extern bool IsChild(IntPtr parent, IntPtr window);

    private readonly DispatcherTimer _pictureClick = new();
    private long? _picturePressedAt;
    private bool _pressHasOtherWork;

    private NativePoint _pointerAt;
    private DateTimeOffset _pointerMovedAt = DateTimeOffset.UtcNow;
    private bool _pointerHidden;

    /// <summary>The left button went down on the picture: the start of a click, unless that press only brought the window to the front or closed a menu.</summary>
    private void BeginPictureClick()
    {
        DropPictureClick();
        if (!_pressHasOtherWork)
        {
            _picturePressedAt = Stopwatch.GetTimestamp();
        }
    }

    /// <summary>The button is up again without a drag: play or pause as soon as no second press can make it a double click.</summary>
    private void FinishPictureClick()
    {
        if (_picturePressedAt is not { } pressedAt)
        {
            return;
        }

        _picturePressedAt = null;
        _pictureClick.Interval = FullscreenChromeController.ClickWait(
            TimeSpan.FromMilliseconds(System.Windows.Forms.SystemInformation.DoubleClickTime), Stopwatch.GetElapsedTime(pressedAt));
        _pictureClick.Start();
    }

    private void DropPictureClick()
    {
        _picturePressedAt = null;
        _pictureClick.Stop();
    }

    /// <summary>Runs with every refresh: hides the pointer once it has rested on the playing picture long enough, and shows it as soon as that is over.</summary>
    private void RestPointer()
    {
        FollowPointer();
        var shell = _session.Shell;
        SetPointerHidden(!_closing && FullscreenChromeController.ShouldHidePointer(
            playing: !shell.IsPaused && !shell.StageEmpty && !_session.IsLoadingStream,
            overPicture: PointerIsOverPicture(),
            windowActive: IsActive,
            menuOrSheetOpen: AnySheetOpen() || SharedMenusAreOpen || QuickMenuIsUp,
            DateTimeOffset.UtcNow,
            _pointerMovedAt));
    }

    /// <summary>Windows also reports a mouse move when only the window under a resting pointer changed, so the place decides.</summary>
    private void FollowPointer()
    {
        if (GetCursorPos(out var at) && (at.X != _pointerAt.X || at.Y != _pointerAt.Y))
        {
            _pointerAt = at;
            WakePointer();
        }
    }

    private void WakePointer()
    {
        _pointerMovedAt = DateTimeOffset.UtcNow;
        SetPointerHidden(false);
    }

    /// <summary>The only place that hides or shows the pointer: Windows counts those calls, and two in a row would need two back.</summary>
    private void SetPointerHidden(bool hidden)
    {
        if (hidden == _pointerHidden)
        {
            return;
        }

        _pointerHidden = hidden;
        if (hidden)
        {
            System.Windows.Forms.Cursor.Hide();
        }
        else
        {
            System.Windows.Forms.Cursor.Show();
        }
    }

    private bool PointerIsOverPicture()
    {
        if (!_engine.Host.IsHandleCreated)
        {
            return false;
        }

        var under = WindowFromPoint(_pointerAt);
        return under == _engine.Host.Handle || IsChild(_engine.Host.Handle, under);
    }
}

public partial class MainWindow
{
    private void TryDragMove()
    {
        try
        {
            DragMove();
        }
        catch (InvalidOperationException)
        {
            // The button was released before the move started; nothing to drag.
        }
    }
}

// Keyboard access to the floating controller, the caption pill and the buttons of the notices. They are popup windows, and Tab never crosses
// from the window into a popup window, so with a video open the controller's buttons could not be reached with Tab at all (the same gap the sheets had).
public partial class MainWindow
{
    private bool FloatingChromeHasKeyboardFocus()
        => (_transportInPopup && TransportBar.IsKeyboardFocusWithin) || (_captionInPopup && CaptionBar.IsKeyboardFocusWithin)
           || OverlayBottomRightLayer.IsKeyboardFocusWithin || OverlayTopLayer.IsKeyboardFocusWithin;

    /// <summary>
    /// The controls Tab visits in the popups. First what leaves again by itself: 다음 화 / 취소 and 폴더 열기 of a notice.
    /// Then the floating chrome, top to bottom: the caption pill (while it shows), then the controller.
    /// </summary>
    private List<System.Windows.Controls.Control> FloatingChromeStops()
    {
        var stops = new List<System.Windows.Controls.Control>();
        if (OverlayBottomRightPopup.IsOpen)
        {
            CollectTabStops(OverlayBottomRightLayer, stops);
        }

        if (OverlayTopPopup.IsOpen)
        {
            CollectTabStops(OverlayTopLayer, stops);
        }

        if (_captionInPopup && CaptionPopup.IsOpen)
        {
            CollectTabStops(CaptionBar, stops);
        }

        if (_transportInPopup && FullscreenTransportPopup.IsOpen)
        {
            CollectTabStops(TransportBar, stops);
        }

        return stops;
    }

    private static void CollectTabStops(DependencyObject parent, List<System.Windows.Controls.Control> into)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is System.Windows.Controls.Control { Focusable: true, IsTabStop: true, IsEnabled: true, IsVisible: true } control)
            {
                into.Add(control);
            }

            CollectTabStops(child, into);
        }
    }

    /// <summary>
    /// Tab (Shift+Tab: backwards) from the window itself enters the floating chrome, and inside it moves from control to control and
    /// round again; Esc (see <see cref="OnPreviewKeyDown"/>) gives focus back to the window. Returns false when there is nothing to do,
    /// so the ordinary order applies.
    /// </summary>
    private bool TabThroughFloatingChrome(bool backwards, bool retry = true)
    {
        var stops = FloatingChromeStops();
        if (!_transportInPopup && !_captionInPopup)
        {
            if (stops.Count == 0)
            {
                return false;
            }

            // The docked bar (nothing open) has the ordinary order, which never gets into a notice: go through both by hand.
            CollectTabStops(PlayerRoot, stops);
        }

        // The control that holds focus itself; failing that the innermost one that contains it (a stop may sit inside another stop).
        var at = stops.FindIndex(stop => stop.IsKeyboardFocused);
        if (at < 0)
        {
            at = stops.FindLastIndex(stop => stop.IsKeyboardFocusWithin);
        }

        if (at < 0 && Keyboard.FocusedElement is not null && !ReferenceEquals(Keyboard.FocusedElement, this))
        {
            return false; // focus is in some other control of the window; its own order applies
        }

        if (retry && _session.Shell.ControlsOverPicture && !FullscreenTransportPopup.IsOpen)
        {
            // The controller is hidden after idle seconds; a key press wakes it, but the popup opens on the next refresh.
            _session.UpdateChromeVisibility(DateTimeOffset.UtcNow);
            ApplyChromeVisibility();
            Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input, new Action(() => TabThroughFloatingChrome(backwards, retry: false)));
            return true;
        }

        if (stops.Count == 0)
        {
            return false;
        }

        var next = at < 0
            ? (backwards ? stops.Count - 1 : 0)
            : (at + (backwards ? -1 : 1) + stops.Count) % stops.Count;
        return stops[next].Focus();
    }
}

public partial class MainWindow
{
    /// <summary>
    /// A popup is its own top-level window. While the main window is dragged, WPF moves popups only when the drag ends, so the panels
    /// stay behind. Changing an offset forces the popup to be placed again, which keeps it on the window at every step.
    /// </summary>
    private void FollowWindowMove()
    {
        // At an edge of the screen the part of the picture that can be seen changes with every step.
        PlaceFloatingTransport();
        PlaceFloatingCaption();
        PlaceSidebarPopup(_session.Shell.SidebarAvailable && _session.Shell.Sidebar.Open);
        foreach (var popup in new[] { SidebarPopup, FullscreenTransportPopup, CaptionPopup, OverlayTopPopup, OverlayTopLeftPopup, OverlayBottomRightPopup, OverlayTopRightPopup, OverlayRightPopup, OverlayCenterPopup })
        {
            if (!popup.IsOpen)
            {
                continue;
            }

            var offset = popup.HorizontalOffset;
            popup.HorizontalOffset = offset + 1;
            popup.HorizontalOffset = offset;
        }

        // The notices wrap and stand on the part of the picture that can be seen.
        UpdateOverlayPopup();
    }

}

public partial class MainWindow
{
    private const double SidebarFloatWidth = SeriesOn.FloatingPlaylistWidthPx * Ui;
    private const double SidebarFloatGap = 8;

    /// <summary>
    /// The playlist is a floating panel with the player's own corner radius. It sits beside the window on the right with a small gap and
    /// the window's height; when the screen has no room there it floats over the picture's right edge instead, so it is never off screen.
    /// Of a window that hangs over an edge of the screen it takes the height, or the part of the picture, that is on the screen.
    /// </summary>
    private void PlaceSidebarPopup(bool open)
    {
        if (PresentationSource.FromVisual(this) is null)
        {
            return;
        }

        var show = open && IsActive && WindowState != WindowState.Minimized;
        if (show)
        {
            var dpi = VisualTreeHelper.GetDpi(this).DpiScaleX;
            var work = System.Windows.Forms.Screen.FromHandle(new System.Windows.Interop.WindowInteropHelper(this).Handle).WorkingArea;
            var rightPx = (Left + ActualWidth) * dpi;
            var needsPx = (SidebarFloatGap + SidebarFloatWidth) * dpi;
            var beside = WindowState == WindowState.Normal && rightPx + needsPx <= work.Right;
            if (beside)
            {
                SidebarPopup.Width = SidebarFloatWidth;
                var from = Math.Max(Top, work.Top / dpi);
                SidebarPopup.Height = Math.Max(0, Math.Min(Top + ActualHeight, work.Bottom / dpi) - from);
                SidebarPopup.HorizontalOffset = ActualWidth + SidebarFloatGap;
                SidebarPopup.VerticalOffset = from - Top;
            }
            else
            {
                // Below the title bar: on top of it the panel would hide 퀵메뉴 and the window buttons of a maximized window.
                const double inset = 8;
                const double top = (CaptionHeight * Ui) + inset;
                var seen = PictureOnScreen();
                SidebarPopup.Width = Math.Min(SidebarFloatWidth, Math.Max(0, seen.Width - inset * 2));
                SidebarPopup.Height = Math.Max(0, seen.Height - top - inset - FloatingTransport.Reach(Ui));
                SidebarPopup.HorizontalOffset = seen.Left + seen.Width - SidebarPopup.Width - inset;
                SidebarPopup.VerticalOffset = seen.Top + top;
            }
        }

        if (SidebarPopup.IsOpen != show)
        {
            SidebarPopup.IsOpen = show;
        }
    }
}
