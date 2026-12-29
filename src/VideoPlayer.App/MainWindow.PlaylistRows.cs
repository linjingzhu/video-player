using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using VideoPlayer.Core.Playback;
using VideoPlayer.Core.Safety;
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

    // The row the keyboard is on while the list is rebuilt. InView: false for someone who scrolled away from it with the wheel.
    private readonly record struct HeldRow(object? Tag, int Index, bool InView);

    private HeldRow? KeyboardRow()
    {
        if (!SidebarList.IsKeyboardFocusWithin)
        {
            return null;
        }

        var row = SidebarList.SelectedItem as ListBoxItem;
        var inView = row is { IsVisible: true }
            && row.TranslatePoint(new Point(0, row.ActualHeight), SidebarList).Y > 0
            && row.TranslatePoint(new Point(0, 0), SidebarList).Y < SidebarList.ActualHeight;
        return new HeldRow(row?.Tag, Math.Max(0, SidebarList.SelectedIndex), inView);
    }

    /// <summary>
    /// The new rows took the keyboard away: it goes back to the same entry, or to the video 이어보기 has just started (that row goes while
    /// its video plays), or to the row that took the place. At once, because a key pressed before a later moment would act on the player.
    /// </summary>
    private void GiveKeyboardBack(HeldRow held, double scrolled)
    {
        var rows = SidebarList.Items.OfType<ListBoxItem>().ToList();
        var row = (held.Tag is null ? null : rows.FirstOrDefault(item => held.Tag.Equals(item.Tag)))
            ?? (held.Tag is SidebarResumeItem resumed && string.Equals(resumed.Path, _session.Current?.Path, PathValidator.PathComparison) ? _playingRow : null)
            ?? rows.Skip(held.Index).FirstOrDefault(item => item.IsEnabled)
            ?? rows.LastOrDefault(item => item.IsEnabled);
        if (row is null)
        {
            return;
        }

        // A row exists only once it was in view, and one that does not exist cannot take the keyboard.
        SidebarList.UpdateLayout();
        SidebarList.ScrollIntoView(row);
        SidebarList.UpdateLayout();
        row.IsSelected = true;
        row.Focus();
        if (!held.InView)
        {
            FindVisualChild<ScrollViewer>(SidebarList)?.ScrollToVerticalOffset(scrolled);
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

    // ---- 실행 취소. The bar goes away by itself, except over an emptied list; Ctrl+Z works for as long as there is something to bring back.
    private void ShowUndoBar(string notice = PlaylistText.RemovedNotice, bool stays = false)
    {
        if (!_session.CanUndoRemoval)
        {
            return;
        }

        PlaylistUndoText.Text = notice;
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
        if (!stays)
        {
            _undoBarTimer.Start();
        }

        AutomationPeer? peer = UIElementAutomationPeer.CreatePeerForElement(PlaylistUndoText);
        peer?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
    }

    // Over an emptied list the bar has no time of its own. With a row in the list again it goes like after any other removal.
    private void LetUndoBarGo()
    {
        if (PlaylistUndoBar.Visibility == Visibility.Visible && _undoBarTimer is { IsEnabled: false } timer)
        {
            timer.Start();
        }
    }

    private void HideUndoBar()
    {
        _undoBarTimer?.Stop();
        PlaylistUndoBar.Visibility = Visibility.Collapsed;
    }

    private void UndoRemoval_Click(object sender, RoutedEventArgs e) => UndoPlaylistRemoval();

    private void UndoPlaylistRemoval()
    {
        var pressedWithKeyboard = PlaylistUndoBar.IsKeyboardFocusWithin && !_mouseDrivenChromeClick;
        if (_session.UndoRemoval())
        {
            _sidebarKey = null;
        }

        HideUndoBar();
        RefreshShell();
        if (pressedWithKeyboard)
        {
            // The button went with its bar; the rows are back.
            GiveKeyboardBack(new HeldRow(_playingRow?.Tag, 0, InView: true), 0);
        }
    }
}
