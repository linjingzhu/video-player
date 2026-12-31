using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using VideoPlayer.Core.Playback;
using VideoPlayer.Core.Safety;
using VideoPlayer.Core.Series;
using VideoPlayer.Core.Shell;
using AutomationProperties = System.Windows.Automation.AutomationProperties;

namespace VideoPlayer.App;

public partial class SeriesPage : UserControl
{
    private SeriesDrillDown? _drill;
    private ResumeStore? _resume;
    private string? _currentPath;
    private string? _treeKey;
    private bool _binding;

    public SeriesPage()
    {
        InitializeComponent();
        // The keyboard starts on 폴더 열기 then, and nothing said why.
        EmptyText.IsVisibleChanged += (_, _) => Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
        {
            if (EmptyText.IsVisible)
            {
                MainWindow.Announce(EmptyText);
            }
        }));
    }

    public event RoutedEventHandler? BackRequested;
    public event RoutedEventHandler? OpenFolderRequested;
    public event EventHandler<SeriesListItem>? EpisodeActivated;

    public void Bind(SeriesDrillDown drill, ResumeStore resume, string? currentPath)
    {
        _drill = drill;
        _resume = resume;
        _currentPath = currentPath;
        _binding = true;
        try
        {
            TitleText.Text = drill.Heading();
            FooterLeftText.Text = drill.FooterLeft();
            ShowEpisodes(drill.ListItems(resume, currentPath));
            var key = TreeKey(drill);
            if (key != _treeKey)
            {
                _treeKey = key;
                RebuildTree(drill);
            }
        }
        finally
        {
            _binding = false;
        }
    }

    // Bind runs four times a second. New rows drop the keyboard focus and the place the list was scrolled to, so for the same episodes
    // only a row that says something else now is replaced; the chosen row, and the focus when it went, are put back then.
    private void ShowEpisodes(IReadOnlyList<SeriesListItem> items)
    {
        EmptyText.Visibility = items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        SeriesGrid.Visibility = items.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        var shown = SeriesGrid.ItemsSource as ObservableCollection<SeriesListItem>;
        if (shown is not null && shown.SequenceEqual(items))
        {
            return;
        }

        var chosen = (SeriesGrid.SelectedItem as SeriesListItem)?.Path;
        var focused = SeriesGrid.IsKeyboardFocusWithin;
        if (shown is null || !shown.Select(row => row.Path).SequenceEqual(items.Select(item => item.Path)))
        {
            SeriesGrid.ItemsSource = new ObservableCollection<SeriesListItem>(items);
        }
        else
        {
            for (var i = 0; i < items.Count; i++)
            {
                if (shown[i] != items[i])
                {
                    shown[i] = items[i];
                }
            }
        }

        if (chosen is null || items.FirstOrDefault(item => item.Path == chosen) is not { } again)
        {
            return;
        }

        SeriesGrid.SelectedItem = again;
        if (focused && !(Keyboard.FocusedElement is DependencyObject now && ItemsControl.ContainerFromElement(SeriesGrid, now) is DataGridRow))
        {
            FocusRow(again);
        }
    }

    private void FocusRow(SeriesListItem item)
    {
        SeriesGrid.UpdateLayout();
        SeriesGrid.ScrollIntoView(item);
        (SeriesGrid.ItemContainerGenerator.ContainerFromItem(item) as DataGridRow)
            ?.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
    }

    /// <summary>Where the keyboard starts on this page: the episode that is playing, else the first one. An empty folder leaves only another one to open.</summary>
    internal void TakeFocus()
    {
        var rows = SeriesGrid.Items.OfType<SeriesListItem>().ToList();
        if ((rows.FirstOrDefault(row => row.Kind == "episode-current") ?? rows.FirstOrDefault()) is not { } start)
        {
            OpenFolderButton.Focus();
            return;
        }

        SeriesGrid.SelectedItem = start;
        FocusRow(start);
    }

    // Runs for every row that comes into view, also when the grid takes an old one for another episode.
    private void SeriesGrid_LoadingRow(object sender, DataGridRowEventArgs e)
    {
        if (e.Row.Item is not SeriesListItem item)
        {
            return;
        }

        // The name in the table leaves the show and the code out. On hover only: with the arrow keys it would cover the next row.
        e.Row.ToolTip = FileNameSanitizer.ForDisplay(System.IO.Path.GetFileName(item.Path));
        ToolTipService.SetShowsToolTipOnKeyboardFocus(e.Row, false);
        AutomationProperties.SetName(e.Row, PlaylistText.Spoken(item));
        AutomationProperties.SetItemStatus(e.Row, PlaylistText.SpokenProgress(item.Progress));
    }

    private static string TreeKey(SeriesDrillDown drill)
        => string.Join('\n', drill.Tree().SelectMany(show =>
            show.Children.Select(season => $"{show.Path}\t{season.Path}\t{season.Selected}").DefaultIfEmpty($"{show.Path}\t\t{show.Selected}")));

    private void RebuildTree(SeriesDrillDown drill)
    {
        SeriesTree.Items.Clear();
        foreach (var show in drill.Tree())
        {
            var showItem = new TreeViewItem
            {
                Header = FolderHeader(show),
                Tag = show,
                IsExpanded = true
            };
            // The header is a panel, and WPF makes no name from one.
            AutomationProperties.SetName(showItem, show.Label);

            foreach (var season in show.Children)
            {
                var seasonItem = new TreeViewItem
                {
                    Header = FolderHeader(season),
                    Tag = season,
                    IsSelected = season.Selected
                };
                AutomationProperties.SetName(seasonItem, season.Label);
                showItem.Items.Add(seasonItem);
            }

            SeriesTree.Items.Add(showItem);
        }

        // Without a folder the tree would be an empty black box beside the hint.
        SeriesTree.Visibility = TreeEdge.Visibility = SeriesTree.Items.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
    }

    private void Back_Click(object sender, RoutedEventArgs e)
        => BackRequested?.Invoke(this, e);

    private void OpenFolder_Click(object sender, RoutedEventArgs e)
        => OpenFolderRequested?.Invoke(this, e);

    private void SeriesTree_Selected(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        if (_binding || _drill is null || SeriesTree.SelectedItem is not TreeViewItem item
            || item.Tag is not SeriesTreeNode node)
        {
            return;
        }

        if (node.Kind == "season")
        {
            var season = FindSeason(node.Path);
            if (season is not null)
            {
                _drill.OpenSeason(season);
            }
        }
        else if (node.Kind == "show")
        {
            var show = _drill.Shows.FirstOrDefault(s =>
                string.Equals(s.RootPath, node.Path, PathValidator.PathComparison));
            if (show is not null)
            {
                _drill.OpenShow(show);
            }
        }

        // The tree already shows this choice; building it again would drop the keyboard focus after one arrow key.
        _treeKey = TreeKey(_drill);
        if (_resume is not null)
        {
            Bind(_drill, _resume, _currentPath);
        }
    }

    private void SeriesGrid_Activate(object sender, MouseButtonEventArgs e)
    {
        // The scroll bar and the empty space below the rows are part of the grid too.
        if (e.OriginalSource is DependencyObject source
            && ItemsControl.ContainerFromElement(SeriesGrid, source) is DataGridRow { Item: SeriesListItem item })
        {
            EpisodeActivated?.Invoke(this, item);
        }
    }

    /// <summary>The window's shortcuts run first: in the folder tree and the episode list, the arrows and Enter belong to the list.</summary>
    internal bool OwnsKey(Key key)
        => key is Key.Up or Key.Down or Key.Left or Key.Right or Key.Enter
           && (SeriesTree.IsKeyboardFocusWithin || SeriesGrid.IsKeyboardFocusWithin);

    private void SeriesGrid_KeyDown(object sender, KeyEventArgs e)
    {
        // The row that has the keyboard: after another folder was chosen in the tree, none is selected yet.
        if (e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.None && e.OriginalSource is DependencyObject source
            && ItemsControl.ContainerFromElement(SeriesGrid, source) is DataGridRow { Item: SeriesListItem item })
        {
            EpisodeActivated?.Invoke(this, item);
            e.Handled = true;
        }
    }

    private SeriesSeason? FindSeason(string folderPath)
        => _drill?.Shows
            .SelectMany(s => s.Seasons)
            .FirstOrDefault(s => string.Equals(s.FolderPath, folderPath, PathValidator.PathComparison));

    // A dock panel gives the name the width that is left, so a long one ends in "…". The whole of it, and where the folder is, shows on hover.
    private static FrameworkElement FolderHeader(SeriesTreeNode node)
    {
        var icon = new MaterialIcon
        {
            Data = (Geometry)Application.Current.FindResource("Material.Folder"),
            Foreground = Tokens.Brush("SkinATextBrush"),
            Width = 16,
            Height = 16,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 8, 0)
        };
        DockPanel.SetDock(icon, Dock.Left);
        var name = new TextBlock
        {
            Text = node.Label,
            FontSize = 13,
            FontWeight = FontWeights.Regular,
            Foreground = Tokens.Brush("SkinATextBrush"),
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        return new DockPanel { Background = Brushes.Transparent, ToolTip = node.Path, Children = { icon, name } };
    }
}
