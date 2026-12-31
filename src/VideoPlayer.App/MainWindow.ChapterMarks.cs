using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using VideoPlayer.Core.Playback;

namespace VideoPlayer.App;

// The seek bar shows the sections of a YouTube video (or the chapters of a file) as gaps in the track. The hint over the pointer says which
// time is there, in every video, with the title of the section where there is one.
public partial class MainWindow
{
    private const double ChapterMarkWidth = 2;
    private string _chapterMarksKey = "";
    private System.Windows.Controls.ToolTip? _seekHint;

    private void PlaceChapterMarks()
    {
        var lefts = ChapterMarks.Lefts(_session.Chapters, _session.Shell.Transport.Duration, SeekHost.ActualWidth, ChapterMarkWidth);
        var key = string.Join(' ', lefts.Select(left => left.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture)));
        if (key != _chapterMarksKey)
        {
            _chapterMarksKey = key;
            ChapterCanvas.Children.Clear();
            foreach (var left in lefts)
            {
                var mark = new System.Windows.Shapes.Rectangle
                {
                    Width = ChapterMarkWidth,
                    Height = ChapterCanvas.Height,
                    Fill = (System.Windows.Media.Brush)FindResource("SeriesOnChromeBrush")
                };
                Canvas.SetLeft(mark, left);
                ChapterCanvas.Children.Add(mark);
            }
        }

        // ← and → on the focused bar go as far as they do on the picture.
        SeekSlider.SmallChange = _session.JumpSeconds;
        UpdateSeekHint();
    }

    private void SeekHost_PreviewMouseMove(object sender, System.Windows.Input.MouseEventArgs e) => UpdateSeekHint();

    private void SeekHost_MouseLeave(object sender, System.Windows.Input.MouseEventArgs e) => UpdateSeekHint();

    /// <summary>Runs on every move over the bar, on every step of a drag and on every tick, because the bar can open or hide under a pointer that rests and raises no event then.</summary>
    private void UpdateSeekHint()
    {
        var duration = _session.Shell.Transport.Duration;
        var width = SeekHost.ActualWidth;
        if (duration <= 0 || width <= 0 || SharedMenusAreOpen || QuickMenuIsUp
            || !GetCursorPos(out var cursor) || PresentationSource.FromVisual(SeekHost) is null
            || !(SeekSlider.IsPointerDragging || PointerIsOn(SeekHost, cursor)))
        {
            if (_seekHint is not null)
            {
                _seekHint.IsOpen = false;
            }

            return;
        }

        _seekHint ??= new System.Windows.Controls.ToolTip
        {
            PlacementTarget = SeekHost,
            Placement = PlacementMode.Custom,
            CustomPopupPlacementCallback = PlaceSeekHint,
            IsHitTestVisible = false
        };
        var along = Math.Clamp(SeekHost.PointFromScreen(new Point(cursor.X, cursor.Y)).X / width, 0, 1);
        _seekHint.Content = ChapterMarks.Hint(_session.Chapters, SeekSlider.IsPointerDragging ? SeekSlider.Value : along * duration);
        _seekHint.LayoutTransform = UiScaleTransform;
        _seekHint.HorizontalOffset = along; // a share of the bar, not a distance; a new one makes WPF ask PlaceSeekHint again
        _seekHint.IsOpen = true;
    }

    /// <summary>Centred over the pointer a little above the bar. WPF asks with the measured size, so the first opening is right too, and then keeps the hint on the screen by itself.</summary>
    private static CustomPopupPlacement[] PlaceSeekHint(Size hint, Size bar, Point along)
        => [new(new Point((bar.Width * along.X) - (hint.Width / 2), -hint.Height - (bar.Height / 4)), PopupPrimaryAxis.Horizontal)];

    /// <summary>While the bar is dragged the read-out says where the video will go, not where it still is.</summary>
    private string TimeOnTheBar()
        => SeekSlider.IsPointerDragging ? _session.Shell.Transport.ReadoutAt(SeekSlider.Value) : _session.Shell.OverlayTime;

    private void SeekSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        // Playback moves the slider as well; only a drag is news here.
        if (SeekSlider is { IsPointerDragging: true })
        {
            OverlayTime.Text = TimeOnTheBar();
            UpdateSeekHint();
        }
    }
}
