using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using VideoPlayer.Core.Playback;
using VideoPlayer.Core.Safety;
using VideoPlayer.Core.Series;
using VideoPlayer.Core.Shell;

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
            FooterRightText.Text = drill.FooterRight();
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

    // Bind runs four times a second. New rows drop the keyboard focus, so they are only made when something in them changed,
    // and the chosen row and the focus are put back then.
    private void ShowEpisodes(IReadOnlyList<SeriesListItem> items)
    {
        if (SeriesGrid.ItemsSource is IEnumerable<SeriesListItem> shown && shown.SequenceEqual(items))
        {
            return;
        }

        var chosen = (SeriesGrid.SelectedItem as SeriesListItem)?.Path;
        var focused = SeriesGrid.IsKeyboardFocusWithin;
        SeriesGrid.ItemsSource = items;
        if (chosen is null || items.FirstOrDefault(item => item.Path == chosen) is not { } again)
        {
            return;
        }

        SeriesGrid.SelectedItem = again;
        if (focused)
        {
            SeriesGrid.UpdateLayout();
            SeriesGrid.ScrollIntoView(again);
            (SeriesGrid.ItemContainerGenerator.ContainerFromItem(again) as DataGridRow)
                ?.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
        }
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
                Header = FolderHeader(show.Label),
                Tag = show,
                IsExpanded = true
            };

            foreach (var season in show.Children)
            {
                var seasonItem = new TreeViewItem
                {
                    Header = FolderHeader(season.Label),
                    Tag = season,
                    IsSelected = season.Selected
                };
                showItem.Items.Add(seasonItem);
            }

            SeriesTree.Items.Add(showItem);
        }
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
        if (SeriesGrid.SelectedItem is SeriesListItem item)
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
        if (e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.None && SeriesGrid.SelectedItem is SeriesListItem item)
        {
            EpisodeActivated?.Invoke(this, item);
            e.Handled = true;
        }
    }

    private SeriesSeason? FindSeason(string folderPath)
        => _drill?.Shows
            .SelectMany(s => s.Seasons)
            .FirstOrDefault(s => string.Equals(s.FolderPath, folderPath, PathValidator.PathComparison));

    private static FrameworkElement FolderHeader(string label)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.Add(new MaterialIcon
        {
            Data = (Geometry)Application.Current.FindResource("Material.Folder"),
            Foreground = Tokens.Brush("SkinATextBrush"),
            Width = 16,
            Height = 16,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 8, 0)
        });
        row.Children.Add(new TextBlock
        {
            Text = label,
            FontSize = 13,
            FontWeight = FontWeights.Regular,
            Foreground = Tokens.Brush("SkinATextBrush"),
            VerticalAlignment = VerticalAlignment.Center
        });
        return row;
    }
}
