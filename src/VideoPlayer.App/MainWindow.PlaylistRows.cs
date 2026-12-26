using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using VideoPlayer.Core.Playback;
using VideoPlayer.Core.Series;
using VideoPlayer.Core.Shell;
using AutomationPeer = System.Windows.Automation.Peers.AutomationPeer;
using AutomationEvents = System.Windows.Automation.Peers.AutomationEvents;
using Border = System.Windows.Controls.Border;
using UIElementAutomationPeer = System.Windows.Automation.Peers.UIElementAutomationPeer;

namespace VideoPlayer.App;

// What a playlist row says besides its name, which row is in view, and the way back after a row was removed.
public partial class MainWindow
{
    private static readonly TimeSpan UndoBarLife = TimeSpan.FromSeconds(10);

    // Filled in place: a saved position arrives every few seconds, and rebuilding the list would drop the keyboard and the scroll.
    private readonly List<(Border Slot, ListBoxItem Row, object Tag)> _watchedSlots = [];
    private int _watchedRevision = -1;
    private string? _revealedPath;
    private DispatcherTimer? _undoBarTimer;

    private Border WatchedSlot() => new() { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) };

    private void RefreshWatchedMarks(bool force)
    {
        if (!force && _watchedRevision == _session.Resume.Revision)
        {
            return;
        }

        _watchedRevision = _session.Resume.Revision;
        foreach (var (slot, row, tag) in _watchedSlots)
        {
            var mark = PlaylistText.Watched(tag switch
            {
                SeriesEpisode episode => _session.Resume.Find(episode.Path, episode.Size),
                MediaIdentity source => _session.Resume.Find(source),
                SidebarResumeItem when _session.Resume.Continue is { } pointer => _session.Resume.Entries.GetValueOrDefault(pointer.Key),
                _ => null
            });
            slot.Visibility = mark is null ? Visibility.Collapsed : Visibility.Visible;
            slot.Child = mark switch
            {
                null => null,
                { Completed: true } => new MaterialIcon
                {
                    Data = (Geometry)FindResource("Material.Check"),
                    Width = 14,
                    Height = 14,
                    Foreground = (Brush)FindResource("SeriesOnAccentBrush")
                },
                _ => new TextBlock { Text = $"{mark.Percent}%", Foreground = (Brush)FindResource("SeriesOnAccentBrush") }
            };
            System.Windows.Automation.AutomationProperties.SetItemStatus(row, mark?.Spoken ?? "");
        }
    }

    /// <summary>
    /// Brings the playing row into view when the panel opens and when another video starts. Someone who is in the list with the pointer
    /// or the keyboard keeps the place they are looking at.
    /// </summary>
    private void RevealPlayingRow(ListBoxItem? playing, string? path, bool inUse)
    {
        var opened = _revealedPath is null;
        if (path == _revealedPath || playing is null)
        {
            return;
        }

        _revealedPath = path;
        if (opened || !inUse)
        {
            // After layout, so a panel that is only now opening has its size; before focus moves into the list (Input priority).
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() => SidebarList.ScrollIntoView(playing)));
        }
    }

    private void KeepPlaylistScroll(double offset)
    {
        if (offset > 0 && FindVisualChild<ScrollViewer>(SidebarList) is { } scroll)
        {
            scroll.ScrollToVerticalOffset(offset);
        }
    }

    private static T? FindVisualChild<T>(DependencyObject parent) where T : DependencyObject
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if ((child as T ?? FindVisualChild<T>(child)) is { } found)
            {
                return found;
            }
        }

        return null;
    }

    // ---- 실행 취소. The bar goes away by itself; Ctrl+Z works for as long as there is something to bring back.
    private void ShowUndoBar()
    {
        if (!_session.CanUndoRemoval)
        {
            return;
        }

        PlaylistUndoBar.Visibility = Visibility.Visible;
        if (_undoBarTimer is null)
        {
            _undoBarTimer = new DispatcherTimer { Interval = UndoBarLife };
            _undoBarTimer.Tick += (_, _) =>
            {
                if (!PlaylistUndoBar.IsMouseOver && !PlaylistUndoBar.IsKeyboardFocusWithin)
                {
                    HideUndoBar();
                }
            };
        }

        _undoBarTimer.Stop();
        _undoBarTimer.Start();
        AutomationPeer? peer = UIElementAutomationPeer.CreatePeerForElement(PlaylistUndoText);
        peer?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
    }

    private void HideUndoBar()
    {
        _undoBarTimer?.Stop();
        PlaylistUndoBar.Visibility = Visibility.Collapsed;
    }

    private void UndoRemoval_Click(object sender, RoutedEventArgs e) => UndoPlaylistRemoval();

    private void UndoPlaylistRemoval()
    {
        if (_session.UndoRemoval())
        {
            _sidebarKey = null;
        }

        HideUndoBar();
        RefreshShell();
    }
}
