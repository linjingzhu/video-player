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
using VideoPlayer.Core.Media;
using VideoPlayer.Core.Playback;
using VideoPlayer.Core.Safety;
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
        NoSubtitlesText.Text = WhyNoSubtitles() ?? "";
        NoSubtitlesText.Visibility = NoSubtitlesText.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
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
            // The tick alone says which one is chosen, as in the menus: a light outline would read as the keyboard focus.
            System.Windows.Automation.AutomationProperties.SetName(button, SubtitleSheetState.SpokenName(row, secondary));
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

    private void OpenSubtitleFile_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = UiCopy.OpenSubtitleFile,
            Filter = SupportedFormats.SubtitleFileFilter,
            Multiselect = true,
            InitialDirectory = _session.IsUrlSource ? null : Path.GetDirectoryName(_session.Current?.Path)
        };
        if (dialog.ShowDialog(this) == true)
        {
            OpenSubtitleFiles(dialog.FileNames);
        }
    }

    /// <summary>
    /// Subtitle files the viewer chose or dropped, of any name and from any folder. The one that suits as 주 자막 shows at once and the notice
    /// names it, because its first line may be minutes away; the others stand in the list.
    /// </summary>
    private void OpenSubtitleFiles(IEnumerable<string> paths)
    {
        var added = paths.Select(_session.AddSubtitleFile).OfType<string>().ToList();
        if ((SubtitleLocator.PreferPrimary(added) ?? added.FirstOrDefault()) is not { } shown)
        {
            RefreshShell();
            return;
        }

        ShowMainPage();
        SelectQuickSubtitleFile(shown, secondary: false, string.Format(added.Count > 1 ? UiCopy.SubtitleFilesOpened : UiCopy.SubtitleFileOpened,
            FileNameSanitizer.ForDisplay(Path.GetFileName(shown)), added.Count));
    }

    // 자막 편집 hands the file to Notepad. What was saved there is read again when this window is used again.
    private (string Path, DateTime Written)? _editedSubtitle;

    private void ReadEditedSubtitleAgain()
    {
        if (_editedSubtitle is not { } edited || !File.Exists(edited.Path))
        {
            return;
        }

        var written = File.GetLastWriteTimeUtc(edited.Path);
        if (written == edited.Written)
        {
            return;
        }

        _editedSubtitle = (edited.Path, written);
        var read = _engine.ReloadSubtitleFile(edited.Path);
        var secondary = string.Equals(edited.Path, QuickSubtitlePath(secondary: true), StringComparison.OrdinalIgnoreCase);
        if (!secondary && !string.Equals(edited.Path, QuickSubtitlePath(secondary: false), StringComparison.OrdinalIgnoreCase))
        {
            // Another subtitle or another video is showing by now.
            return;
        }

        // A file that could not be read the last time is gone from the player and has to be added again.
        if (!read && !_engine.SelectSubtitleFile(edited.Path, secondary))
        {
            ReportFailure(UiCopy.SubtitleUnreadable);
            return;
        }

        SetQuickSessionSubtitle(edited.Path, secondary);
        _session.Shell.ClipBanner.Show(ClipBannerKind.Info, UiCopy.SubtitleReloaded);
        RefreshShell();
    }

    private void SubtitlesClose_Click(object sender, RoutedEventArgs e)
    {
        _session.CloseSubtitleSheet();
        RefreshShell();
    }
}
