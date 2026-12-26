using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using VideoPlayer.Core.Playback;

namespace VideoPlayer.App;

// The sections of a YouTube video (or the chapters of a file) on the seek bar: a gap in the track where one starts, and its title over the pointer.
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

        // The controller can hide under a pointer that does not move; its popup then raises no MouseLeave.
        if (_seekHint is { IsOpen: true } && (!SeekHost.IsMouseOver || !SeekHost.IsVisible || _session.Chapters.Count == 0))
        {
            _seekHint.IsOpen = false;
        }
    }

    private void SeekHost_PreviewMouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        var duration = _session.Shell.Transport.Duration;
        if (_session.Chapters.Count == 0 || duration <= 0 || SeekHost.ActualWidth <= 0)
        {
            return;
        }

        var x = Math.Clamp(e.GetPosition(SeekHost).X, 0, SeekHost.ActualWidth);
        _seekHint ??= new System.Windows.Controls.ToolTip
        {
            PlacementTarget = SeekHost,
            Placement = PlacementMode.Top,
            VerticalOffset = -4,
            IsHitTestVisible = false
        };
        _seekHint.Content = ChapterMarks.Hint(_session.Chapters, x / SeekHost.ActualWidth * duration);
        _seekHint.HorizontalOffset = x - (_seekHint.ActualWidth / 2);
        _seekHint.IsOpen = true;
    }

    private void SeekHost_MouseLeave(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (_seekHint is not null)
        {
            _seekHint.IsOpen = false;
        }
    }
}
