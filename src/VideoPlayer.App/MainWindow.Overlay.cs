using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using VideoPlayer.Core.Shell;
using VideoPlayer.Core.Subtitles;

namespace VideoPlayer.App;

/// <summary>
/// The native video panel (WindowsFormsHost) always paints above the WPF content of its own window, so a sheet or a
/// notice laid over it in that window is hidden behind the picture even though it is in the UI tree and the screen
/// reader sees it. Everything that has to be seen over the picture therefore lives in popup windows of its own, the way
/// the floating controller and the caption do. Subtitles are not part of it: mpv draws them itself.
///
/// There is one small popup per screen position (top centre, bottom right, top right, right, centre), each only as big
/// as what it holds and placed over the picture by <see cref="PlaceOverlays"/>. One popup as big as the picture does not
/// work: WPF cuts a transparent popup down to about 6.2 million pixels (a maximized 4K stage is 8 million) and then puts
/// it on the wrong monitor, and an area that large would also swallow the clicks meant for the video.
/// </summary>
public partial class MainWindow
{
    private const double NoticeGap = 16;
    private const double SheetGap = 24;

    private (Popup Popup, FrameworkElement Layer, Func<Size, Size, Point> At)[] _overlayParts = [];

    private void InitOverlayPopups()
    {
        _overlayParts =
        [
            (OverlayTopPopup, OverlayTopLayer, (size, area) => new Point((area.Width - size.Width) / 2, BelowCaption(NoticeGap))),
            // In a narrow window the controller reaches the corner, so 다음 화 in the bottom right corner has to sit above it.
            (OverlayBottomRightPopup, OverlayBottomRightLayer, (size, area) => new Point(area.Width - size.Width, area.Height - size.Height - (_transportInPopup ? FloatingTransport.Reach(Ui) : 0))),
            (OverlayTopLeftPopup, OverlayTopLeftLayer, (size, area) => new Point(0, BelowCaption(NoticeGap) + BannerInTheWay(size, area))),
            // The capture sheet hangs from the top right, where the caption bar keeps 퀵메뉴 and the window buttons: its popup starts below them,
            // because its shadow takes clicks as well. The sheet itself has 8 of its gap in the popup.
            (OverlayTopRightPopup, OverlayTopRightLayer, (size, area) => new Point(area.Width - size.Width, _captionInPopup ? CaptionHeight * Ui : (SheetGap - 8) * Ui)),
            (OverlayRightPopup, OverlayRightLayer, (size, area) => new Point(area.Width - size.Width, (area.Height - size.Height) / 2)),
            (OverlayCenterPopup, OverlayCenterLayer, (size, area) => new Point((area.Width - size.Width) / 2, (area.Height - size.Height) / 2)),
        ];

        // A popup is placed by its own size, so it is placed again whenever what it holds changes size (a longer notice, a sheet that grows).
        foreach (var part in _overlayParts)
        {
            var layer = part.Layer;
            layer.SizeChanged += (_, _) => PlaceOverlays();
            part.Popup.Opened += (_, _) =>
            {
                MatchPopupScale(layer);
                PlaceOverlays();
            };
        }

        // The ticked row can stand below the end of a long list, and the sheet would look as if nothing was chosen.
        OverlayRightPopup.Opened += (_, _) => Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() =>
            PrimarySubtitleRows.Children.OfType<Button>().FirstOrDefault(row => row.Tag is SubtitleTrackRow { Selected: true })?.BringIntoView()));
    }

    /// <summary>
    /// WPF draws a popup's content at the scale of the monitor the popup window was first created on. Over a window that begins
    /// on another monitor (maximized, or dragged half across) that is a different scale from the window's own, and the sheet
    /// comes out two thirds of its size on a 150% screen. The content is scaled by the difference so it is the size the window uses.
    /// </summary>
    private void MatchPopupScale(FrameworkElement layer)
    {
        var window = VisualTreeHelper.GetDpi(this).DpiScaleX;
        var shown = VisualTreeHelper.GetDpi(layer).DpiScaleX;
        var factor = (shown > 0 && Math.Abs(window - shown) > 0.01 ? window / shown : 1) * Ui;
        var current = layer.LayoutTransform is ScaleTransform scale ? scale.ScaleX : 1;
        if (Math.Abs(current - factor) > 0.001)
        {
            layer.LayoutTransform = new ScaleTransform(factor, factor);
        }
    }

    /// <summary>
    /// The floating title bar sits over the top of the picture while paused or hovered; what hangs from the top starts below it.
    /// The popup is moved, its content keeps the same margin: seen on a real screen, a popup that grew just after it opened
    /// went on drawing at its first size, and the status text stayed cut in half for the whole video.
    /// </summary>
    private double BelowCaption(double margin) => _captionInPopup ? Math.Max(0, (CaptionHeight * Ui) + 8 - (margin * Ui)) : 0;

    /// <summary>A long notice reaches the corner in a narrow window; the status text then goes below it instead of behind it.</summary>
    private double BannerInTheWay(Size text, Size area)
    {
        if (!Shown(CaptureBanner, ClipBanner))
        {
            return 0;
        }

        var banner = ContentSize(OverlayTopLayer);
        return (area.Width - banner.Width) / 2 < text.Width ? banner.Height : 0;
    }

    private static Size ContentSize(FrameworkElement layer)
    {
        if (layer.IsLoaded && layer.ActualWidth > 0)
        {
            return new Size(layer.ActualWidth * Ui, layer.ActualHeight * Ui);
        }

        layer.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        var scale = layer.LayoutTransform is ScaleTransform transform ? transform.ScaleX : 1;
        return new Size(layer.DesiredSize.Width / scale * Ui, layer.DesiredSize.Height / scale * Ui);
    }

    /// <summary>
    /// Puts every popup at its position inside the picture area: the stage minus the thin strip at the window edge that
    /// WindowChrome keeps for resizing (a popup over that strip would take the clicks meant for the border). The offset
    /// is set before the popup opens, like the floating controller's, so the window is created where it will stay.
    /// </summary>
    private void PlaceOverlays()
    {
        if (_overlayParts.Length == 0)
        {
            return;
        }

        // Placed relative to the window root, like the floating controller: a popup placed relative to the picture area was opened
        // at 100% scale (too small) whenever the picture area began on another monitor, as a maximized window does.
        var stage = VideoHostBorder.TranslatePoint(new Point(0, 0), PlayerRoot);
        var pad = VideoHostBorder.Padding;
        var area = new Size(
            Math.Max(0, VideoHostBorder.ActualWidth - pad.Left - pad.Right),
            Math.Max(0, VideoHostBorder.ActualHeight - pad.Top - pad.Bottom));
        foreach (var (popup, layer, at) in _overlayParts)
        {
            var spot = at(ContentSize(layer), area);
            popup.HorizontalOffset = stage.X + pad.Left + spot.X;
            popup.VerticalOffset = stage.Y + pad.Top + spot.Y;
        }
    }

    private bool AnyOverlayVisible()
        => OverlaySkip.Visibility == Visibility.Visible
           || NextCtaPanel.Visibility == Visibility.Visible
           || CaptureBanner.Visibility == Visibility.Visible
           || CaptureSheet.Visibility == Visibility.Visible
           || JumpSecondsOverlay.Visibility == Visibility.Visible
           || SubtitleSheet.Visibility == Visibility.Visible
           || ClipBanner.Visibility == Visibility.Visible
           || ClipOverlay.Visibility == Visibility.Visible;

    private static bool Shown(params UIElement[] items) => items.Any(item => item.Visibility == Visibility.Visible);

    /// <summary>Opens each overlay popup while something in it is showing and closes it otherwise.</summary>
    private void UpdateOverlayPopup()
    {
        if (_overlayParts.Length == 0)
        {
            return;
        }

        // A popup is not cut at the window's edge, it hangs out of it: a long file name wraps inside the picture instead.
        var room = Math.Max(240, (VideoHostBorder.ActualWidth / Ui) - (NoticeGap * 2));
        CaptureBanner.MaxWidth = ClipBanner.MaxWidth = Math.Min(720, room);
        StatusBar.MaxWidth = Math.Min(640, room);
        // Centred on the picture, the subtitle sheet ends above the controller; the rest of a long list scrolls.
        SubtitleSheet.MaxHeight = Math.Max(240, (VideoHostBorder.ActualHeight - (2 * (FloatingTransport.Reach(Ui) + 8))) / Ui);

        var hadKeyboardFocus = _overlayParts.Any(part => part.Layer.IsKeyboardFocusWithin);
        var host = IsActive && WindowState != WindowState.Minimized && VideoHostBorder.IsVisible;

        foreach (var part in _overlayParts)
        {
            if (part.Popup.IsOpen)
            {
                MatchPopupScale(part.Layer);
            }
        }

        // What was just made visible inside a closed popup is not measured yet. Opened like that the popup starts at the size of
        // its margins, grows at once and paints only the first size: seen in the running app, 다음 화 was open and not on the screen.
        UpdateLayout();
        PlaceOverlays();
        SetOverlayOpen(OverlayTopPopup, host && Shown(CaptureBanner, ClipBanner));
        SetOverlayOpen(OverlayTopLeftPopup, host && Shown(StatusBar, OverlaySkip));
        SetOverlayOpen(OverlayBottomRightPopup, host && Shown(NextCtaPanel));
        SetOverlayOpen(OverlayTopRightPopup, host && Shown(CaptureSheet));
        SetOverlayOpen(OverlayRightPopup, host && Shown(SubtitleSheet));
        SetOverlayOpen(OverlayCenterPopup, host && Shown(JumpSecondsOverlay, ClipOverlay));

        // A sheet that closes while the keyboard is inside it must hand the keys back to the player.
        if (hadKeyboardFocus && !AnySheetOpen())
        {
            Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() =>
            {
                if (!_overlayParts.Any(part => part.Layer.IsKeyboardFocusWithin))
                {
                    FocusStage();
                }
            }));
        }
    }

    private static void SetOverlayOpen(Popup popup, bool open)
    {
        if (popup.IsOpen != open)
        {
            popup.IsOpen = open;
        }
    }

    private bool AnySheetOpen()
    {
        var shell = _session.Shell;
        return shell.Clip.Open || shell.Capture.Open || shell.Jump.Open || shell.Subtitles.Open;
    }

    private FrameworkElement? OpenSheet()
    {
        var shell = _session.Shell;
        if (shell.Clip.Open)
        {
            return ClipSheet;
        }

        if (shell.Capture.Open)
        {
            return CaptureSheet;
        }

        if (shell.Jump.Open)
        {
            return JumpSecondsSheet;
        }

        return shell.Subtitles.Open ? SubtitleSheet : null;
    }

    /// <summary>
    /// Tab never crosses from the window into a popup window, so with a sheet open the first Tab (Shift+Tab: the last
    /// control) is taken into the sheet by hand; from there Tab cycles inside its popup and Esc closes it.
    /// </summary>
    private bool EnterOverlayWithTab(bool backwards)
    {
        if (OpenSheet() is not { IsVisible: true } sheet || sheet.IsKeyboardFocusWithin)
        {
            return false;
        }

        return sheet.MoveFocus(new TraversalRequest(backwards ? FocusNavigationDirection.Last : FocusNavigationDirection.First));
    }
}
