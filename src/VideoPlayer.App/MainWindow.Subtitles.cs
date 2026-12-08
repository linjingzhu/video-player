using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using VideoPlayer.App.Clip;
using VideoPlayer.App.Playback;
using VideoPlayer.App.Projection;
using VideoPlayer.Core.Capture;
using VideoPlayer.Core.Clip;
using VideoPlayer.Core.Library;
using VideoPlayer.Core.Playback;
using VideoPlayer.Core.Shell;
using VideoPlayer.Core.Subtitles;
using Path = System.IO.Path;

namespace VideoPlayer.App;

public partial class MainWindow
{
    private void BindSubtitleRows()
    {
        FillSubtitleRows(SecondarySubtitleRows, _session.Shell.Subtitles.SecondaryRows, secondary: true);
        FillSubtitleRows(PrimarySubtitleRows, _session.Shell.Subtitles.PrimaryRows, secondary: false);
    }

    private void FillSubtitleRows(StackPanel host, IReadOnlyList<SubtitleTrackRow> rows, bool secondary)
    {
        host.Children.Clear();
        foreach (var row in rows)
        {
            var label = new TextBlock { Text = row.Label, VerticalAlignment = VerticalAlignment.Center };
            var mark = new MaterialIcon
            {
                Data = (Geometry)FindResource("Material.Check"),
                Width = 16,
                Height = 16,
                Visibility = row.Selected ? Visibility.Visible : Visibility.Collapsed,
                Foreground = (System.Windows.Media.Brush)FindResource("PackAccentBrush"),
                HorizontalAlignment = System.Windows.HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center
            };
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Grid.SetColumn(mark, 1);
            grid.Children.Add(label);
            grid.Children.Add(mark);

            var button = new Button
            {
                Content = grid,
                Tag = (secondary, row.Path),
                Style = (Style)FindResource("SubtitleRowButton")
            };
            if (row.Selected)
            {
                button.BorderBrush = (System.Windows.Media.Brush)FindResource("PackAccentBrush");
                button.BorderThickness = new Thickness(1.5);
            }

            button.Click += SubtitleRow_Click;
            host.Children.Add(button);
        }
    }

    private void SubtitleRow_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button button || button.Tag is not ValueTuple<bool, string?> tagged)
        {
            return;
        }

        var (secondary, path) = tagged;
        SelectQuickSubtitleFile(path, secondary);
    }
}
