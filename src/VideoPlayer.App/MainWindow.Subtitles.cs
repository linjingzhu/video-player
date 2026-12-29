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
    private string? _subtitleRowsKey;

    // The refresh runs four times a second. Building the rows again each time threw away the button under the pointer between press
    // and release, and with it the click, and the keyboard focus.
    private void BindSubtitleRows()
    {
        var primary = SubtitleRows(secondary: false);
        var secondary = SubtitleRows(secondary: true);
        var key = string.Join('\n', primary.Concat(secondary).Select(row => $"{row.Path}\t{row.TrackId}\t{row.Label}\t{row.Selected}"));
        if (key == _subtitleRowsKey)
        {
            return;
        }

        _subtitleRowsKey = key;
        var hosts = new[] { PrimarySubtitleRows, SecondarySubtitleRows };
        var focused = hosts.FirstOrDefault(host => host.IsKeyboardFocusWithin);
        var place = focused?.Children.OfType<Button>().ToList().FindIndex(button => button.IsKeyboardFocused) ?? -1;
        FillSubtitleRows(PrimarySubtitleRows, primary, secondary: false);
        FillSubtitleRows(SecondarySubtitleRows, secondary, secondary: true);
        if (focused is not null && place >= 0 && place < focused.Children.Count)
        {
            focused.UpdateLayout();
            focused.Children[place].Focus();
        }
    }

    private IReadOnlyList<SubtitleTrackRow> SubtitleRows(bool secondary)
        => _session.Shell.Subtitles.Rows(secondary, _session.EmbeddedSubtitleTracks, _engine.IsOpen ? _engine.SelectedSubtitleTrack(secondary) : null);

    private void FillSubtitleRows(StackPanel host, IReadOnlyList<SubtitleTrackRow> rows, bool secondary)
    {
        host.Children.Clear();
        foreach (var row in rows)
        {
            var label = new TextBlock { Text = row.ShortLabel, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
            var mark = new MaterialIcon
            {
                Data = (Geometry)FindResource("Material.Check"),
                Width = 16,
                Height = 16,
                Visibility = row.Selected ? Visibility.Visible : Visibility.Collapsed,
                Foreground = (System.Windows.Media.Brush)FindResource("PackAccentBrush"),
                Margin = new Thickness(8, 0, 0, 0),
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
                Tag = row,
                ToolTip = row.ShortLabel == row.Label ? null : row.Label,
                Style = (Style)FindResource("SubtitleRowButton")
            };
            System.Windows.Automation.AutomationProperties.SetName(button, SubtitleSheetState.SpokenName(row, secondary));
            if (row.Selected)
            {
                button.BorderBrush = (System.Windows.Media.Brush)FindResource("PackAccentBrush");
                button.BorderThickness = new Thickness(1.5);
            }

            button.Click += (_, _) => SelectSubtitleRow(row, secondary);
            host.Children.Add(button);
        }
    }

    private void SelectSubtitleRow(SubtitleTrackRow row, bool secondary)
    {
        if (row.TrackId is { } track)
        {
            SelectQuickEmbeddedSubtitle(track, secondary);
        }
        else
        {
            SelectQuickSubtitleFile(row.Path, secondary);
        }
    }

    private void SubtitlesClose_Click(object sender, RoutedEventArgs e)
    {
        _session.CloseSubtitleSheet();
        RefreshShell();
    }
}
