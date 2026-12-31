using System.Windows;
using System.Windows.Controls;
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

    private (Popup Popup, FrameworkElement Layer, Func<Size, Size, Point> At)[] _overlayParts = [];

    private void InitOverlayPopups()
    {
        _overlayParts =
        [
            (OverlayTopPopup, OverlayTopLayer, (size, area) => new Point(CentredOnSeen(size.Width, area.Width), HiddenTop() + BelowCaption(NoticeGap))),
            // In a narrow window the controller reaches the corner, so 다음 화 in the bottom right corner has to sit above it.
            (OverlayBottomRightPopup, OverlayBottomRightLayer, (size, area) => new Point(area.Width - size.Width, area.Height - size.Height - ControlsReach)),
            (OverlayTopLeftPopup, OverlayTopLeftLayer, (size, area) => new Point(SeenAcross(area.Width).From, HiddenTop() + BelowCaption(NoticeGap) + BannerInTheWay(size, area))),
            // The capture sheet hangs from the top right, where the caption bar keeps 퀵메뉴 and the window buttons: the whole popup starts below
            // them, because the shadow around the sheet takes clicks as well.
            (OverlayTopRightPopup, OverlayTopRightLayer, (size, area) => new Point(area.Width - size.Width, _captionInPopup ? CaptionHeight * Ui : 0)),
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

    /// <summary>Where the picture area begins, from the left of <c>PlayerRoot</c>.</summary>
    private double AreaLeft => VideoHostBorder.TranslatePoint(new Point(0, 0), PlayerRoot).X + VideoHostBorder.Padding.Left;

    /// <summary>
    /// How much of the picture area is over the top edge of the screen. The title bar stands at the top of what can be seen, so what
    /// hangs from the top is counted from there.
    /// </summary>
    private double HiddenTop()
        => Math.Max(0, PictureOnScreen().Top - VideoHostBorder.TranslatePoint(new Point(0, 0), PlayerRoot).Y - VideoHostBorder.Padding.Top);

    /// <summary>
    /// What of the picture area's width can be seen, from its left edge: a window may hang over a side of the screen. A notice is centred
    /// on this part and no wider than it; WPF would otherwise push it back to the edge of the screen, past the edge of the window.
    /// </summary>
    private (double From, double To) SeenAcross(double width)
    {
        var seen = PictureOnScreen();
        var from = Math.Clamp(seen.Left - AreaLeft, 0, width);
        return (from, Math.Clamp(seen.Left + seen.Width - AreaLeft, from, width));
    }

    private double CentredOnSeen(double size, double width)
    {
        var (from, to) = SeenAcross(width);
        return from + ((to - from - size) / 2);
    }

    /// <summary>A long notice reaches the corner in a narrow window; the status text then goes below it instead of behind it.</summary>
    private double BannerInTheWay(Size text, Size area)
    {
        if (!Shown(CaptureBanner, ClipBanner))
        {
            return 0;
        }

        var banner = ContentSize(OverlayTopLayer);
        return CentredOnSeen(banner.Width, area.Width) - SeenAcross(area.Width).From < text.Width ? banner.Height : 0;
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
        var beside = new Size(Math.Max(0, area.Width - UnderPlaylist()), area.Height);
        foreach (var (popup, layer, at) in _overlayParts)
        {
            var size = ContentSize(layer);
            var spot = at(size, size.Width <= beside.Width ? beside : area);
            popup.HorizontalOffset = stage.X + pad.Left + spot.X;
            popup.VerticalOffset = stage.Y + pad.Top + spot.Y;
        }
    }

    /// <summary>
    /// How much of the picture lies under the playlist, from the right: it stands there when it has no room beside the window (maximized, or a
    /// large window). The countdown with its 취소, the sheets and the notices go beside it then, as long as they fit.
    /// </summary>
    private double UnderPlaylist()
        => SidebarPopup.IsOpen ? Math.Max(0, PlayerRoot.ActualWidth - VideoHostBorder.Padding.Right - SidebarPopup.HorizontalOffset) : 0;

    /// <summary>Puts a notice into its line; the lines end between words. Read out is the sentence, not its lines.</summary>
    private void Say(TextBlock line, string sentence) => WholeWordsLine.Show(line, sentence, RoomFor(line));

    private double RoomFor(TextBlock line)
        => line == StatusText ? StatusBar.MaxWidth
            : line == CaptureBannerText ? RoomIn(CaptureBanner, CaptureBannerFolderButton)
            : RoomIn(ClipBanner, ClipBannerFolderButton);

    private static double RoomIn(Border banner, Button folder)
    {
        var room = banner.MaxWidth - banner.Padding.Left - banner.Padding.Right - (banner.BorderThickness.Left * 2);
        if (folder.Visibility == Visibility.Visible)
        {
            folder.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            room -= folder.DesiredSize.Width;
        }

        return room;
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
        var (from, to) = SeenAcross(Math.Max(0, VideoHostBorder.ActualWidth - UnderPlaylist()));
        var room = Math.Max(240, ((to - from) / Ui) - (NoticeGap * 2));
        CaptureBanner.MaxWidth = ClipBanner.MaxWidth = Math.Min(720, room);
        StatusBar.MaxWidth = Math.Min(640, room);
        foreach (var line in new[] { StatusText, CaptureBannerText, ClipBannerText })
        {
            Say(line, WholeWordsLine.Sentence(line));
        }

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
