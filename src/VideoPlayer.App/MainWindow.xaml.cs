using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shell;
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
using VideoPlayer.Core.Series;
using VideoPlayer.Core.Shell;
using VideoPlayer.Core.Subtitles;
using Path = System.IO.Path;

namespace VideoPlayer.App;

public partial class MainWindow : Window
{
    private readonly PlaybackSession _session;
    private readonly DispatcherTimer _timer;
    private readonly MpvMediaEngine _engine;
    private FfmpegClipRunner _clipRunner = new();
    private bool _fullscreen;
    private bool _syncingVolumeUi;
    private string? _sidebarKey;
    private string? _sidebarLabels;
    private ListBoxItem? _playingRow;
    private bool _transportInPopup;
    private WindowChrome? _windowedChrome;
    private WindowState _windowedState = WindowState.Normal;
    private WindowStyle _windowedStyle = WindowStyle.None;

    public MainWindow() : this(CrashLog.DefaultDirectory())
    {
    }

    internal MainWindow(string dataDirectory)
    {
        InitializeComponent();
        foreach (var panel in VideoPanels())
        {
            panel.Origin = PlayerRoot;
        }

        ApplyUiScale();
        InitializeFocusRules();
        StateChanged += (_, _) => SyncCaptionButtons();
        InitRoundedCorners();
        InitDpiFollow();
        InitPopupScale();
        InitVideoFit();

        _engine = new MpvMediaEngine();
        _session = new PlaybackSession(_engine, dataDirectory, new WindowsProjectionHost());
        ApplyWindowMemory(_session.Window);
        InitTopmost();
        PlayerHost.Child = _engine.Host;
        _engine.Host.MouseDoubleClick += (_, _) => Dispatcher.BeginInvoke(new Action(ToggleFullscreen));
        _engine.Host.MouseUp += OnVideoHostMouseUp;
        InitStageDrag();
        InitChromeRefreshHooks();
        _engine.Host.MouseWheel += OnVideoHostMouseWheel;
        ApplySidebar();
        AttachStepperRepeat();
        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        _timer.Tick += (_, _) =>
        {
            try
            {
                OnTick();
            }
            catch
            {
                // WPF starts a timer again only after a tick that came through. The error is told and the player goes on (see App), but without
                // this the time on the bar, the notices and the end of a video would stand still until the app is closed.
                _timer.Stop();
                _timer.Start();
                throw;
            }
        };
        _timer.Start();
        RefreshShell();
        InitAnnouncements();
    }

    public void OpenFromCommandLine(IEnumerable<string> paths)
    {
        Activate();
        OpenPaths(paths);
    }

    public void ReportFailure(string message)
    {
        _session.Shell.Status.Fail(message);
        RefreshShell();
    }

    private void OnTick()
    {
        ExpireBanners();
        TrackPointerActivity();
        if (!OverlayTopLeftPopup.IsOpen)
        {
            _session.Shell.Status.Hold(DateTimeOffset.UtcNow);
        }

        // 구간 저장 and 캡처 are about the video that ended: the next one must not take their place while they are open or at work.
        if (_session.IsCapturing || AnySheetOpen() || QuickMenuPopup.IsOpen || SharedMenusAreOpen || System.Windows.Interop.ComponentDispatcher.IsThreadModal)
        {
            _session.AutoNextOffer.Hold(DateTimeOffset.UtcNow);
        }

        _session.Tick(DateTimeOffset.UtcNow);
        RefreshShell();
        FitWindowToVideo();
    }

    private void RefreshShell()
    {
        var shell = _session.Shell;
        CaptionTitle.Text = UiCopy.AppTitle;
        Title = _session.Current is { } cur
            ? $"{UiCopy.AppTitle} — {(_session.IsYouTube ? _session.TitleCaption : _session.IsUrlSource ? OpenUrlRules.DisplayName(cur.Path) : Path.GetFileName(cur.Path))}"
            : UiCopy.AppTitle;
        UpdateYouTubeChrome();
        _youTubeListSheet?.FollowPlayer();
        UpdateSnapshotButton();
        // A failure message wins; otherwise a YouTube video that has not started shows the loading notice, also after an automatic next.
        var loading = !shell.Status.Visible && _session.IsLoadingStream;
        Say(StatusText, loading ? UiCopy.YouTubeOpening : shell.Status.Text);
        StatusBar.Visibility = shell.Status.Visible || loading ? Visibility.Visible : Visibility.Collapsed;
        OverlayTime.Text = TimeOnTheBar();
        // A screen reader gets the readable value, not the raw 0..duration number of the slider.
        System.Windows.Automation.AutomationProperties.SetItemStatus(SeekSlider, shell.OverlayTime);
        SpeedBadge.Visibility = Math.Abs(_session.Speed - 1.0) > 0.001 ? Visibility.Visible : Visibility.Collapsed;
        SpeedBadge.Text = PlaybackSpeed.Format(_session.Speed);
        OverlaySubtitle.Text = shell.OverlaySubtitle;
        OverlaySecondarySubtitle.Text = shell.OverlaySecondarySubtitle;
        OverlaySkip.Text = shell.OverlaySkip;
        OverlaySkip.Visibility = string.IsNullOrWhiteSpace(shell.OverlaySkip)
            ? Visibility.Collapsed
            : Visibility.Visible;
        ApplyJumpSecondsChrome();
        EmptyStageCover.Visibility = shell.StageEmpty ? Visibility.Visible : Visibility.Collapsed;
        PlayerHost.Visibility = shell.StageEmpty ? Visibility.Hidden : Visibility.Visible;
        RefreshStartPage();
        // With nothing open the transport buttons have nothing to act on, so they are disabled rather than silently doing nothing.
        var hasMedia = !shell.StageEmpty;
        foreach (var button in new[] { PlayButton, StopButton, SkipBackButton, SkipForwardButton })
        {
            button.IsEnabled = hasMedia;
        }

        SeekSlider.IsEnabled = hasMedia;
        PlayIcon.Visibility = shell.IsPaused ? Visibility.Visible : Visibility.Collapsed;
        PauseIcon.Visibility = shell.IsPaused ? Visibility.Collapsed : Visibility.Visible;
        PlayButton.ToolTip = (shell.IsPaused ? "재생" : "일시정지") + " (Space)";
        System.Windows.Automation.AutomationProperties.SetName(PlayButton, shell.IsPaused ? "재생" : "일시정지");
        ApplyChromeMenus(shell);
        SubtitleSheet.Visibility = shell.Subtitles.Open ? Visibility.Visible : Visibility.Collapsed;
        if (shell.Subtitles.Open)
        {
            BindSubtitleRows();
        }
        NextCtaButton.Content = shell.NextEpisode.Label;
        System.Windows.Automation.AutomationProperties.SetName(NextCtaButton, shell.NextEpisode.SpokenName);
        System.Windows.Automation.AutomationProperties.SetName(CancelAutoNextButton, $"{shell.NextEpisode.Name} {shell.NextEpisode.CancelLabel}");
        NextCtaPanel.Visibility = shell.NextEpisode.ShowCta ? Visibility.Visible : Visibility.Collapsed;
        CancelAutoNextButton.Visibility = shell.NextEpisode.AutoNextPending ? Visibility.Visible : Visibility.Collapsed;
        if (shell.StageEmpty || shell.Transport.Duration <= 0)
        {
            SeekSlider.Maximum = 1;
            SeekSlider.Value = 0;
        }
        else
        {
            SeekSlider.Maximum = shell.Transport.Duration;
            if (!SeekSlider.IsPointerDragging)
            {
                SeekSlider.Value = shell.Transport.Position;
            }
        }

        BindSidebar();
        SeriesPage.Bind(
            _session.Series,
            _session.Resume,
            _session.Current is { Kind: MediaSourceKind.LocalFile } file
                ? file.Path
                : null);
        ApplySidebar();
        ApplyChromeVisibility();
        ApplyCaptureChrome();
        RefreshClipChrome();
        PlaceChapterMarks();
        UpdateOverlayPopup();
        SyncVolumeUi();
        RefreshQuickMenuState();
    }


    private void BindSidebar()
    {
        if (!_session.Shell.Sidebar.Open)
        {
            // The undo bar is left as it is: over an emptied list it has to be there when the panel opens again.
            _revealedPath = null;
            return;
        }

        if (!_session.CanUndoRemoval)
        {
            HideUndoBar();
        }

        var currentPath = _session.Current is { Kind: MediaSourceKind.LocalFile } current ? current.Path : null;
        var season = _session.Series.Shows
            .SelectMany(show => show.Seasons)
            .FirstOrDefault(candidate => candidate.Episodes.Any(episode =>
                string.Equals(episode.Path, currentPath, PathValidator.PathComparison)));
        if (_session.Current is null)
        {
            season ??= _session.Series.Season;
        }
        if (_session.IsUrlSource)
        {
            season = null;
        }

        // Taking the playing video out of the list does not stop it.
        var currentRemoved = _session.Current is { } open && _session.IsEpisodeRemoved(open.Path);

        // A file opened on its own has no scanned season; its folder mates still make up the list.
        IReadOnlyList<SeriesEpisode> folderEpisodes = season?.Episodes ?? [];
        if (season is null && currentPath is not null && !_session.IsUrlSource
            && (currentRemoved
                ? _session.FolderEpisodes.Count > 0
                : _session.FolderEpisodes.Count > 1
                  && _session.FolderEpisodes.Any(episode => string.Equals(episode.Path, currentPath, PathValidator.PathComparison))))
        {
            folderEpisodes = _session.FolderEpisodes;
        }

        folderEpisodes = _session.OrderEpisodes(folderEpisodes.Where(episode => !_session.IsEpisodeRemoved(episode.Path)));
        // The video that is playing already has its row.
        var resume = _session.Current is { } playingNow && _session.Resume.Continue?.Key == playingNow.Key ? null : _session.Shell.Sidebar.Resume;
        var recent = _session.Shell.Sidebar.RecentSeries;
        ApplyPlaylistViewToggle();
        var currentLabel = _session.Current is { } shown
            ? shown.Kind == MediaSourceKind.LocalFile ? PlaylistText.Title(Path.GetFileName(shown.Path)) : _session.UrlLabel(shown.Path)
            : null;
        // Asked again on every refresh: the title of the video that is playing arrives a few seconds after the row.
        var resumeLabel = resume is null ? null : OpenUrlRules.IsAcceptedHttpUrl(resume.Path) ? _session.UrlLabel(resume.Path) : PlaylistText.Title(resume.Label);
        var resumeListed = resume is not null && folderEpisodes.Any(episode => string.Equals(episode.Path, resume.Path, PathValidator.PathComparison));
        var key = string.Join('\n', new[] { _session.PlaylistThumbnails ? "thumbs" : "list", currentRemoved ? "removed" : "", _session.Current?.Path, season?.FolderPath, resume?.Path }
            .Concat(folderEpisodes.Select(episode => episode.Path))
            .Concat(recent.Select(series => series.FolderPath)));
        var labels = $"{currentLabel}\n{resumeLabel}";
        var inUse = SidebarList.IsMouseOver || SidebarList.IsKeyboardFocusWithin;
        if (key == _sidebarKey && labels == _sidebarLabels)
        {
            RefreshWatchedMarks(force: false);
            RevealPlayingRow(_playingRow, _session.Current?.Path, inUse);
            return;
        }

        _sidebarKey = key;
        _sidebarLabels = labels;
        var held = KeyboardRow();
        var scrolled = FindVisualChild<ScrollViewer>(SidebarList)?.VerticalOffset ?? 0;
        SidebarList.Items.Clear();
        _watchedSlots.Clear();
        _playingRow = null;
        PlaylistHeading.Text = PlaylistHeadingFor(folderEpisodes.Count > 0, season, currentPath);
        var names = PlaylistText.NamesOf(folderEpisodes.Select(episode => episode.FileName));
        if (resume is not null)
        {
            // The heading names the show of the episodes below, not that of a video from another folder.
            var name = resumeListed ? PlaylistText.EpisodeRow(resume.Label, names) : resumeLabel;
            SidebarList.Items.Add(SidebarRow($"{UiCopy.ContinueWatching} · {name}", resume, removable: true, mediaPath: resume.Path, fullName: $"{UiCopy.ContinueWatching} · {resumeLabel}"));
        }

        var hasEpisodes = folderEpisodes.Count > 0;
        if (hasEpisodes)
        {
            foreach (var episode in folderEpisodes)
            {
                var playing = string.Equals(episode.Path, currentPath, PathValidator.PathComparison);
                var row = SidebarRow(PlaylistText.EpisodeRow(episode.FileName, names), episode, removable: true, playing: playing, mediaPath: episode.Path, fullName: PlaylistText.Title(episode.FileName));
                row.ToolTip = episode.FileName;
                row.IsSelected = playing;
                _playingRow = playing ? row : _playingRow;
                SidebarList.Items.Add(row);
            }
        }
        else if (!currentRemoved && _session.Current is { } source)
        {
            var row = SidebarRow(currentLabel!, source, removable: true, playing: true, mediaPath: source.Path);
            row.IsSelected = true;
            _playingRow = row;
            SidebarList.Items.Add(row);
        }

        if (SidebarList.Items.Count == 0 && recent.Count == 0)
        {
            // Not an entry (no Tag), but the keyboard can stand on it: P and Esc close the panel only from inside.
            SidebarList.Items.Add(new ListBoxItem
            {
                Content = _session.Current is null ? "파일이나 폴더를 열면 목록이 표시됩니다." : "재생목록이 비어 있습니다.",
                IsHitTestVisible = false
            });
        }

        if (recent.Count > 0 && PlaylistHeading.Text != UiCopy.SidebarTitle)
        {
            SidebarList.Items.Add(SidebarHeading(UiCopy.SidebarTitle));
        }

        foreach (var series in recent)
        {
            SidebarList.Items.Add(SidebarRow(series.Title, series, removable: true));
        }

        ClearPlaylistButton.IsEnabled = SidebarList.Items.OfType<ListBoxItem>().Any(item => item.Tag is not null);
        // No heading over a list with nothing in it.
        PlaylistHeading.Visibility = ClearPlaylistButton.IsEnabled ? Visibility.Visible : Visibility.Collapsed;
        if (ClearPlaylistButton.IsEnabled)
        {
            LetUndoBarGo();
        }

        RefreshWatchedMarks(force: true);
        KeepPlaylistScroll(scrolled);
        if (held is { } place)
        {
            GiveKeyboardBack(place, scrolled);
        }

        RevealPlayingRow(_playingRow, _session.Current?.Path, inUse);
    }

    private string PlaylistHeadingFor(bool hasEpisodes, SeriesSeason? season, string? currentPath)
    {
        if (!hasEpisodes)
        {
            // One video on its own is neither: the recent ones have this title further down.
            return _session.Current is { } open && !_session.IsEpisodeRemoved(open.Path) ? UiCopy.NowPlaying : UiCopy.SidebarTitle;
        }

        if (season is not null && _session.Series.Shows.FirstOrDefault(show => show.Seasons.Contains(season)) is { } owner)
        {
            return PlaylistText.SeasonHeading(owner, season);
        }

        return Path.GetDirectoryName(currentPath) is { Length: > 0 } folder ? PlaylistText.FolderHeading(folder) : UiCopy.SidebarTitle;
    }

    // A section title in the list: smaller, muted, not selectable, so it cannot be mistaken for a file.
    private ListBoxItem SidebarHeading(string text) => new()
    {
        Content = new TextBlock { Text = text, FontSize = 11, Foreground = (Brush)FindResource("SeriesOnSecondaryBrush") },
        Padding = new Thickness(14, 14, 14, 4),
        IsEnabled = false,
        Focusable = false,
        IsHitTestVisible = false
    };

    /// <param name="fullName">What the tooltip and a screen reader say when the visible label leaves something out.</param>
    private ListBoxItem SidebarRow(string label, object tag, bool removable = false, bool playing = false, string? mediaPath = null, string? fullName = null)
    {
        var thumbs = _session.PlaylistThumbnails;
        var text = new TextBlock { Text = label, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
        FrameworkElement title = text;
        if (playing)
        {
            // The selection moves with the arrow keys; this mark stays on the title that is actually playing.
            text.FontWeight = FontWeights.SemiBold;
            var mark = new MaterialIcon
            {
                Data = (Geometry)FindResource("Material.PlayArrow"),
                Width = 12,
                Height = 12,
                Margin = new Thickness(0, 0, 6, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Foreground = (Brush)FindResource("SeriesOnAccentBrush")
            };
            var line = new DockPanel();
            DockPanel.SetDock(mark, Dock.Left);
            line.Children.Add(mark);
            line.Children.Add(text);
            title = line;
        }

        if (thumbs)
        {
            // Two lines of whole pixels. Natural ones (14.6) round down as a pair at 100 %, and WPF then cut a name longer than two in the first.
            text.TextWrapping = TextWrapping.Wrap;
            text.LineHeight = 16;
            text.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;
            text.MaxHeight = 32;
        }

        object content = title;
        var watched = WatchedSlot();
        if (removable)
        {
            // The remove button sits at the right end and appears on hover and on the selected row (App.xaml PlaylistRemoveButton).
            var icon = new MaterialIcon { Data = (Geometry)FindResource("Material.Close"), Width = 14, Height = 14 };
            icon.SetBinding(ForegroundProperty, new Binding("Foreground") { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.FindAncestor, typeof(System.Windows.Controls.Primitives.ButtonBase), 1) });
            var remove = new Button
            {
                Content = icon,
                Style = (Style)FindResource("PlaylistRemoveButton"),
                ToolTip = "재생목록에서 제거",
                Margin = new Thickness(8, -4, -6, -4)
            };
            System.Windows.Automation.AutomationProperties.SetName(remove, "재생목록에서 제거");
            remove.Click += (_, e) =>
            {
                e.Handled = true;
                RemoveSidebarItem(tag);
            };
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Grid.SetColumn(watched, 1);
            Grid.SetColumn(remove, 2);
            grid.Children.Add(title);
            grid.Children.Add(watched);
            grid.Children.Add(remove);
            content = grid;
        }

        if (thumbs)
        {
            // Picture on the left, the name (and the remove button) filling the rest.
            var row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition());
            var size = tag switch { SeriesEpisode episode => episode.Size, MediaIdentity source => source.Size, SidebarResumeItem resume => resume.Size, _ => 0 };
            var cell = ThumbnailCell(mediaPath, size, mediaPath is null ? "Material.Folder" : "Material.PlayArrow");
            ((FrameworkElement)content).Margin = new Thickness(10, 0, 0, 0);
            Grid.SetColumn((FrameworkElement)content, 1);
            row.Children.Add(cell);
            row.Children.Add((FrameworkElement)content);
            content = row;
        }

        var item = new ListBoxItem { Content = content, ToolTip = fullName ?? label, Tag = tag };
        if (thumbs)
        {
            // The right edge of list view (14), so the × stays where it is when the view changes.
            item.Padding = new Thickness(10, 6, 14, 6);
        }

        _watchedSlots.Add((watched, item, tag));
        return NamedRow(item, fullName ?? label, playing);
    }

    /// <summary>
    /// Without a name a row whose content is a panel is read out as its type name. The full title shows on hover only:
    /// moving through the list with the arrow keys would otherwise put it over the next row.
    /// </summary>
    private static ListBoxItem NamedRow(ListBoxItem item, string label, bool playing)
    {
        System.Windows.Automation.AutomationProperties.SetName(item, playing ? $"{UiCopy.NowPlaying} · {label}" : label);
        ToolTipService.SetShowsToolTipOnKeyboardFocus(item, false);
        return item;
    }

    // ---- Dragging a folder episode to another place in the list. The target is shown as a line between two rows.
    private Point? _sidebarDragStart;
    private ListBoxItem? _sidebarDragRow;

    private ListBoxItem? SidebarRowAt(Point point)
        => SidebarList.InputHitTest(point) is DependencyObject hit
           && ItemsControl.ContainerFromElement(SidebarList, hit) is ListBoxItem row ? row : null;

    private void Sidebar_PreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        var row = e.OriginalSource is DependencyObject source && FindParent<Button>(source) is null ? SidebarRowAt(e.GetPosition(SidebarList)) : null;
        _sidebarDragRow = row is { Tag: SeriesEpisode } ? row : null;
        _sidebarDragStart = _sidebarDragRow is null ? null : e.GetPosition(null);
    }

    private void Sidebar_PreviewMouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed || _sidebarDragStart is not { } start || _sidebarDragRow is not { Tag: SeriesEpisode episode })
        {
            return;
        }

        var now = e.GetPosition(null);
        if (Math.Abs(now.X - start.X) < SystemParameters.MinimumHorizontalDragDistance
            && Math.Abs(now.Y - start.Y) < SystemParameters.MinimumVerticalDragDistance)
        {
            return;
        }

        _sidebarDragStart = null;
        _sidebarDragRow = null;
        var data = new System.Windows.DataObject(SidebarDragFormat, episode.Path);
        try
        {
            System.Windows.DragDrop.DoDragDrop(SidebarList, data, System.Windows.DragDropEffects.Move);
        }
        finally
        {
            PlaylistDropLine.Visibility = Visibility.Collapsed;
        }
    }

    private const string SidebarDragFormat = "Ieseo.PlaylistEpisode";

    // Where a drop at this point would land: the episode to stand before (null = the end) and the y of the line, or null when not on the list of episodes.
    private (string? BeforePath, double LineY)? SidebarDropSpot(Point point)
    {
        var rows = SidebarList.Items.OfType<ListBoxItem>().Where(item => item.Tag is SeriesEpisode).ToList();
        if (rows.Count == 0)
        {
            return null;
        }

        var row = SidebarRowAt(point);
        bool after;
        if (row is { Tag: SeriesEpisode })
        {
            after = point.Y > row.TranslatePoint(new Point(0, row.ActualHeight / 2), SidebarList).Y;
        }
        else
        {
            var last = rows[^1];
            if (!last.IsVisible || point.Y <= last.TranslatePoint(new Point(0, last.ActualHeight), SidebarList).Y)
            {
                return null; // over a heading or another kind of row, with the last episode below it or not scrolled to yet
            }

            row = last;
            after = true;
        }

        var index = rows.IndexOf(row);
        var before = after ? (index + 1 < rows.Count ? rows[index + 1] : null) : row;
        var y = row.TranslatePoint(new Point(0, after ? row.ActualHeight : 0), PlaylistDropHost).Y - 1;
        return ((before?.Tag as SeriesEpisode)?.Path, y);
    }

    private void Sidebar_DragOver(object sender, System.Windows.DragEventArgs e)
    {
        e.Handled = true;
        if (!e.Data.GetDataPresent(SidebarDragFormat) || SidebarDropSpot(e.GetPosition(SidebarList)) is not { } spot)
        {
            e.Effects = System.Windows.DragDropEffects.None;
            PlaylistDropLine.Visibility = Visibility.Collapsed;
            return;
        }

        e.Effects = System.Windows.DragDropEffects.Move;
        PlaylistDropLine.Margin = new Thickness(10, Math.Max(0, spot.LineY), 10, 0);
        PlaylistDropLine.Visibility = Visibility.Visible;
    }

    private void Sidebar_DragLeave(object sender, System.Windows.DragEventArgs e)
        => PlaylistDropLine.Visibility = Visibility.Collapsed;

    private void Sidebar_Drop(object sender, System.Windows.DragEventArgs e)
    {
        e.Handled = true;
        PlaylistDropLine.Visibility = Visibility.Collapsed;
        if (e.Data.GetData(SidebarDragFormat) is not string path || SidebarDropSpot(e.GetPosition(SidebarList)) is not { } spot)
        {
            return;
        }

        if (_session.MoveEpisode(path, spot.BeforePath))
        {
            _sidebarKey = null;
            RefreshShell();
        }
    }

    // Takes a row out of the panel. Videos leave the playlist (files stay, playback goes on); 이어보기 and a recent series leave the history.
    private void RemoveSidebarItem(object tag)
    {
        switch (tag)
        {
            case SeriesEpisode episode:
                _session.RemoveEpisode(episode.Path);
                break;
            case MediaIdentity source:
                _session.RemoveEpisode(source.Path);
                break;
            case SidebarResumeItem:
                _session.RemoveContinueWatching();
                break;
            case SidebarSeriesItem series:
                _session.RemoveRecentSeries(series.FolderPath);
                break;
            default:
                return;
        }

        _sidebarKey = null;
        RefreshShell();
        ShowUndoBar();
    }

    private void ClearPlaylist_Click(object sender, RoutedEventArgs e)
    {
        // No question first: everything that goes comes back with 실행 취소, which stays for as long as the list is empty. What is gone for good
        // once something else is opened are shortcuts: the files, their positions and 최근 파일 stay, and a folder comes back when it is opened.
        _session.ClearPlaylist();
        _sidebarKey = null;
        RefreshShell();
        ShowUndoBar(PlaylistText.ClearedNotice, stays: true);
        if (!_mouseDrivenChromeClick)
        {
            // The button that was pressed is grey now and cannot keep the keyboard.
            PlaylistUndoButton.Focus();
        }
    }

    private void ApplyWindowMemory(WindowMemory memory)
    {
        PlaceWindow(memory.Bounds.KeepOn(new WindowBounds(
            SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop,
            SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight)));
        WindowState = WindowState.Normal;
        // The screen it lands on and the scale of that screen are known once the window exists; it is not shown yet.
        SourceInitialized += (_, _) =>
        {
            var work = WorkArea();
            LimitMinimumSize(work);
            PlaceWindow(memory.Bounds == WindowBounds.Default
                ? WindowBounds.FirstStart(work)
                : new WindowBounds(Left, Top, Width, Height).FitTo(work, work == memory.WorkArea, MinWidth, MinHeight));
        };
    }

    private void PlaceWindow(WindowBounds bounds)
    {
        Left = bounds.X;
        Top = bounds.Y;
        Width = bounds.Width;
        Height = bounds.Height;
    }

    /// <summary>What the taskbar leaves free of the screen this window is on, in the units of Left and Width.</summary>
    private WindowBounds WorkArea()
    {
        var scale = PresentationSource.FromVisual(this)?.CompositionTarget?.TransformToDevice.M11 ?? 1;
        var work = System.Windows.Forms.Screen.FromHandle(new System.Windows.Interop.WindowInteropHelper(this).Handle).WorkingArea;
        return new WindowBounds(work.Left / scale, work.Top / scale, work.Width / scale, work.Height / scale);
    }

    private void ApplySidebar()
    {
        var open = _session.Shell.SidebarAvailable && _session.Shell.Sidebar.Open;
        SidebarPanel.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
        PlaceSidebarPopup(open);
        SidebarToggle.IsEnabled = _session.Shell.SidebarAvailable;
        if (!_session.Shell.SidebarAvailable)
        {
            SidebarToggle.ToolTip = UiCopy.SidebarHiddenInFullscreen;
            return;
        }

        SidebarToggle.ToolTip = (open ? "재생목록 닫기" : "재생목록 열기") + " (P)";
        System.Windows.Automation.AutomationProperties.SetItemStatus(SidebarToggle, open ? "열림" : "닫힘");
    }

    private void ApplyChromeMenus(PlayerShell shell)
    {
        foreach (var menu in ChromeMenus)
        {
            SetMenuHeader(menu, "skipBack", shell.Transport.SkipBackLabel);
            SetMenuHeader(menu, "skipForward", shell.Transport.SkipForwardLabel);
            SetMenuHeader(menu, "speed", PlaybackSpeed.MenuHeader(shell.Transport.Speed));
            SetMenuEnabled(menu, "stop", _session.Current is not null);
            // A row that would do nothing is grey and says why (MenuReasons).
            foreach (var tag in new[] { "playPause", "skipBack", "skipForward", "repeat", "rotate" })
            {
                SetMenuEnabled(menu, tag, _session.Engine.IsOpen);
            }

            SetMenuHeader(menu, "playPause", shell.IsPaused ? "재생" : "일시정지");
            SetMenuChecked(menu, "repeat", _session.PlaybackLoopOn);
            SetMenuEnabled(menu, "prev", shell.Transport.HasPrevious);
            SetMenuEnabled(menu, "next", shell.Transport.HasNext);
            // The playlist panel opens beside the picture in a window, and is not available in fullscreen.
            SetMenuEnabled(menu, "sidebar", shell.SidebarAvailable);
            SetMenuEnabled(menu, "autoNext", !_session.IsUrlSource || _session.IsYouTube);
            SetMenuChecked(menu, "autoNext", _session.AutoNext);
            SetMenuChecked(menu, "alwaysOnTop", _session.AlwaysOnTop);
            SetMenuChecked(menu, "hdrAuto", _session.HdrMode == HdrMode.Auto);
            SetMenuChecked(menu, "hdrOff", _session.HdrMode == HdrMode.Off);
            SetMenuHeader(menu, "playTo", shell.PlayTo.MenuLabel);
            SetMenuEnabled(menu, "capture", _session.CanCapture);
            SetMenuEnabled(menu, "clip", _session.Engine.IsOpen && !_session.IsUrlSource);
            SetMenuEnabled(menu, "summary", SummarySupported);
            SetMenuEnabled(menu, "saveAs", _session.CanSaveAs);
            SetMenuEnabled(menu, "youtubeDownload", YouTubeDownload.CanDownload(_session.Current?.Path));
            SetMenuEnabled(
                menu,
                "youtubeSection",
                YouTubeDownload.CanDownloadSection(
                    _session.Current?.Path,
                    _session.Shell.Clip.InMark,
                    _session.Shell.Clip.OutMark));
            SetMenuEnabled(menu, "youtubeListSave", YouTubeListSave.CanSave(_session.Current?.Path));
            // A YouTube picture never shows subtitles in the player, so the row is not offered as a switch that is on.
            SetMenuEnabled(menu, "captions", !_session.IsYouTube);
            SetMenuChecked(menu, "captions", _session.Shell.Transport.CaptionsOn && !_session.IsYouTube);
            SetMenuEnabled(menu, "subtitles", _session.CanShowSubtitles);
        }

        ShellMenuHooks.Apply(this);
    }


    // Finds an item at the top of the menu or inside a submenu such as 유튜브.
    private static MenuItem? FindMenuByTag(ItemsControl? parent, string tag)
    {
        foreach (var item in parent?.Items.OfType<MenuItem>() ?? Enumerable.Empty<MenuItem>())
        {
            if (tag.Equals(item.Tag as string, StringComparison.Ordinal))
            {
                return item;
            }

            if (item.HasItems && FindMenuByTag(item, tag) is { } nested)
            {
                return nested;
            }
        }

        return null;
    }

    private static void SetMenuEnabled(ContextMenu? menu, string tag, bool enabled)
    {
        var item = FindMenuByTag(menu, tag);
        if (item is not null)
        {
            item.IsEnabled = enabled;
        }
    }

    private static void SetMenuChecked(ContextMenu? menu, string tag, bool isChecked)
    {
        var item = FindMenuByTag(menu, tag);
        if (item is not null)
        {
            item.IsChecked = isChecked;
        }
    }

    private static void SetMenuHeader(ContextMenu? menu, string tag, string header)
    {
        var item = FindMenuByTag(menu, tag);
        if (item is not null)
        {
            item.Header = header;
        }
    }

    private void OpenContextMenu(Button button)
    {
        if (button.ContextMenu is not { } menu)
        {
            return;
        }

        _recentMenuKey = null;
        ApplyChromeMenus(_session.Shell);
        ScaleMenu(menu);
        menu.Closed -= ChromeMenuClosed;
        menu.Closed += ChromeMenuClosed;
        menu.PlacementTarget = button;
        menu.Placement = PlacementMode.Bottom;
        menu.IsOpen = true;
    }

    // The controller is a popup that closes when the window loses activation; a menu opened from it must keep it up, and release it again on close.
    private void ChromeMenuClosed(object sender, RoutedEventArgs e)
    {
        ApplyChromeVisibility();
        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input, new Action(FocusStage));
    }

    // Shift+F10 / the Menu key: the keyboard has no cursor, so the 보기 menu opens at the centre of the stage instead.
    private void OpenStageMenuFromKeyboard()
    {
        if (QuickMenuButton.ContextMenu is not { } menu)
        {
            return;
        }

        _recentMenuKey = null;
        ApplyChromeMenus(_session.Shell);
        ScaleMenu(menu);
        FrameworkElement target = VideoHostBorder.IsVisible ? VideoHostBorder : this;
        menu.PlacementTarget = target;
        menu.Placement = PlacementMode.Center;
        menu.HorizontalOffset = 0;
        menu.VerticalOffset = 0;
        menu.IsOpen = true;
    }

    private bool _stageMenuKeyDown;

    private static bool IsStageMenuKey(Key pressed)
        => (pressed == Key.F10 && Keyboard.Modifiers == ModifierKeys.Shift)
           || (pressed == Key.Apps && Keyboard.Modifiers == ModifierKeys.None);

    private void OnPreviewKeyUp(object sender, KeyEventArgs e)
    {
        var released = e.Key == Key.System ? e.SystemKey : e.Key;
        if (_stageMenuKeyDown && released is Key.F10 or Key.Apps)
        {
            _stageMenuKeyDown = false;
            e.Handled = true;
            OpenStageMenuFromKeyboard();
        }
    }

    private void Shortcuts_Click(object sender, RoutedEventArgs e) => ShowShortcuts();

    private void ShowShortcuts()
    {
        CloseQuickMenu();
        new ShortcutsDialog { Owner = this, MaxHeight = WorkArea().Height }.ShowDialog();
    }

    private void OpenStageMenuAtCursor()
    {
        if (QuickMenuButton.ContextMenu is not { } menu)
        {
            return;
        }

        _recentMenuKey = null;
        ApplyChromeMenus(_session.Shell);
        ScaleMenu(menu);
        // The native video host raises no WPF mouse events, so PlacementMode.MousePoint would use a stale position.
        // Read the real cursor from Win32 (screen pixels) and place the menu relative to the stage: Relative placement
        // follows the stage's own monitor scale, which an absolute point does not on mixed-DPI setups.
        var cursor = GetCursorPos(out var native) ? new Point(native.X, native.Y) : PointToScreen(Mouse.GetPosition(this));
        var local = PresentationSource.FromVisual(VideoHostBorder) is null ? new Point() : VideoHostBorder.PointFromScreen(cursor);
        menu.PlacementTarget = VideoHostBorder;
        menu.Placement = PlacementMode.Relative;
        menu.HorizontalOffset = local.X;
        menu.VerticalOffset = local.Y;
        menu.IsOpen = true;
    }

    private void OnVideoHostMouseWheel(object? sender, System.Windows.Forms.MouseEventArgs e)
    {
        if (e.Delta == 0)
        {
            return;
        }

        var direction = e.Delta > 0 ? 1 : -1;
        Dispatcher.BeginInvoke(new Action(() =>
        {
            _session.NudgeVolumeBySteps(direction);
            RefreshShell();
        }));
    }

    private bool StageVolumeKeyAllowed()
    {
        if (Keyboard.Modifiers != ModifierKeys.None)
        {
            return false;
        }

        if (QuickMenuPopup.IsOpen || SharedMenusAreOpen)
        {
            return false;
        }

        return Keyboard.FocusedElement is not (
            System.Windows.Controls.Primitives.TextBoxBase
            or System.Windows.Controls.ListBox
            or System.Windows.Controls.ListBoxItem
            or System.Windows.Controls.Slider
            or System.Windows.Controls.ComboBox);
    }

    private void OnVideoHostMouseUp(object? sender, System.Windows.Forms.MouseEventArgs e)
    {
        if (e.Button != System.Windows.Forms.MouseButtons.Right)
        {
            return;
        }

        Dispatcher.BeginInvoke(new Action(() =>
        {
            if (FullscreenChromeController.ShouldOpenStageMenuFromRightClick(
                    onVideoStage: true,
                    onTransportOrMenu: false))
            {
                OpenStageMenuAtCursor();
            }
        }));
    }

    private void Video_RightClick(object sender, MouseButtonEventArgs e)
    {
        var onTransportOrMenu = OriginatesOnTransportOrMenu(e.OriginalSource as DependencyObject);
        if (!FullscreenChromeController.ShouldOpenStageMenuFromRightClick(
                onVideoStage: !onTransportOrMenu,
                onTransportOrMenu: onTransportOrMenu))
        {
            return;
        }

        OpenStageMenuAtCursor();
        e.Handled = true;
    }

    private void QuickMenuButton_Click(object sender, RoutedEventArgs e) => ToggleQuickMenu();

    private void Hamburger_Click(object sender, RoutedEventArgs e) => OpenContextMenu(HamburgerButton);

    private void SyncCaptionButtons()
    {
        var maximized = WindowState == WindowState.Maximized;
        MaximizeButton.ToolTip = maximized ? "복원" : "최대화";
        System.Windows.Automation.AutomationProperties.SetName(MaximizeButton, maximized ? "복원" : "최대화");
        MaximizeIcon.Visibility = maximized ? Visibility.Collapsed : Visibility.Visible;
        RestoreIcon.Visibility = maximized ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Minimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void Maximize_Click(object sender, RoutedEventArgs e)
        => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private void CloseWindow_Click(object sender, RoutedEventArgs e) => Close();

    // Opening a YouTube link waits for yt-dlp on this thread, so the window cannot repaint meanwhile.
    // Show the notice and a wait cursor first and let one render pass run, then open.
    private void OpenUrlWithNotice(string? url)
    {
        if (!YouTubeUrl.IsYouTube(url))
        {
            _session.OpenUrl(url);
            return;
        }

        Say(StatusText, UiCopy.YouTubeOpening);
        StatusBar.Visibility = Visibility.Visible;
        UpdateOverlayPopup();
        Mouse.OverrideCursor = Cursors.Wait;
        try
        {
            Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.Render);
            _session.OpenUrl(url);
        }
        finally
        {
            Mouse.OverrideCursor = null;
        }
    }

    private void OpenUrl_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenUrlDialog { Owner = this };
        if (dialog.ShowDialog() == true && dialog.State.CanOpen)
        {
            OpenUrlWithNotice(dialog.Url);
            ShowMainPage();
            RefreshShell();
        }
    }

    // Looked up when the start page appears or the video of the row changes, not with every refresh: it asks the disk.
    private ContinueWatching? _offered;

    private void RefreshStartPage()
    {
        var pointer = _session.Shell.StageEmpty ? _session.Resume.Continue : null;
        if (ReferenceEquals(pointer, _offered))
        {
            return;
        }

        _offered = pointer;
        var offer = pointer is null ? null : _session.ContinueOffer();
        EmptyResumeButton.Visibility = offer is null ? Visibility.Collapsed : Visibility.Visible;
        if (offer is { } last)
        {
            EmptyResumeTitle.Text = $"{UiCopy.ContinueWatching} · {last.Title}";
            EmptyResumePlace.Text = string.Format(UiCopy.ContinueFrom, TransportState.Format(last.Position));
            EmptyResumeButton.ToolTip = last.Title;
            System.Windows.Automation.AutomationProperties.SetName(EmptyResumeButton, $"{EmptyResumeTitle.Text} · {EmptyResumePlace.Text}");
        }
    }

    private void EmptyResume_Click(object sender, RoutedEventArgs e)
    {
        _session.ContinueWatching();
        ShowMainPage();
        // If it could not be opened, look again whether the file is there.
        _offered = null;
        RefreshShell();
    }

    private void OpenFile_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Filter = SupportedFormats.OpenFileFilter,
            Multiselect = true
        };
        if (dialog.ShowDialog(this) == true)
        {
            OpenPaths(dialog.FileNames);
        }
    }

    private async void SaveAs_Click(object sender, RoutedEventArgs e)
    {
        if (!_session.CanSaveAs || _session.Current is not { } current)
        {
            return;
        }

        if (DownloadRunning || SummaryRunning)
        {
            ShowSummaryBanner(ClipBannerKind.Info, DownloadBusyText);
            return;
        }

        using var dialog = new SaveFileDialog
        {
            Title = UiCopy.SaveAs,
            FileName = UrlSaveAs.SuggestedFileName(current.Path),
            Filter = SupportedFormats.VideoFileFilter
        };
        if (dialog.ShowDialog(DialogOwner) != System.Windows.Forms.DialogResult.OK)
        {
            return;
        }

        await SaveCurrentUrlAsync(dialog.FileName);
    }

    private bool _savingYouTubeList;

    // yt-dlp reads the playlist on a worker thread (it can take a minute); the list itself is only changed on this one.
    private async void YouTubeListSave_Click(object sender, RoutedEventArgs e)
    {
        var path = _session.Current?.Path;
        if (_savingYouTubeList || !YouTubeListSave.CanSave(path))
        {
            return;
        }

        var title = _session.TitleCaption;
        var ytdlp = YtDlpLocator.ResolveFromEnvironment();
        var answers = new RecordingYouTubeProcess(YouTubeListSave.Process);
        _savingYouTubeList = true;
        try
        {
            if (YouTubeUrl.TryGetPlaylistId(path) is not null)
            {
                _session.Shell.ClipBanner.Show(ClipBannerKind.Info, UiCopy.YouTubeListLoading);
                RefreshShell();
                await Task.Run(() => YouTubeListSave.Save(new YouTubeListStore(), path, title, ytdlp, answers));
            }
        }
        finally
        {
            _savingYouTubeList = false;
        }

        if (_closing)
        {
            return;
        }

        var saved = _session.SaveYouTubeList(path, title, ytdlp, answers);
        if (saved.Success)
        {
            _session.Shell.ClipBanner.Show(ClipBannerKind.Info, saved.Status);
        }
        else
        {
            // The reason is in the status line; only the loading text has to go.
            _session.Shell.ClipBanner.Clear();
            _session.Shell.Status.Fail(saved.Status);
        }

        RefreshShell();
    }

    private void YouTubeOpenAtStart_Click(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem item)
        {
            _session.OpenYouTubeListAtStart = item.IsChecked;
            RefreshShell();
        }
    }

    // Called once after the window is shown. Skipped when the app was started to open files, and in the
    // smoke run, which must close the window without a modal sheet in the way.
    internal void OpenYouTubeListAtStartIfWanted(bool launchedWithFiles)
    {
        if (!_session.OpenYouTubeListAtStart
            || launchedWithFiles
            || Environment.GetEnvironmentVariable("IESEO_SKIP_STARTUP_SHEET") is { Length: > 0 })
        {
            return;
        }

        Dispatcher.BeginInvoke(
            System.Windows.Threading.DispatcherPriority.ApplicationIdle,
            new Action(() => YouTubeListSheet_Click(this, new RoutedEventArgs())));
    }

    // The one opened last, also after it was closed: OnClosing waits for the export that ended with it.
    private YouTubeListSheet? _youTubeListSheet;

    private void YouTubeListSheet_Click(object sender, RoutedEventArgs e)
    {
        var sheet = new YouTubeListSheet(_session, YtDlpLocator.ResolveFromEnvironment()) { Owner = this, MaxHeight = WorkArea().Height };
        _youTubeListSheet = sheet;
        if (sheet.ShowDialog() == true && sheet.PlayId is { } id)
        {
            OpenUrlWithNotice(YouTubeUrl.WatchUrl(id));
            ShowMainPage();
        }

        RefreshShell();
    }

    private void YouTubeSaved_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not MenuItem { Uid: { Length: > 0 } id })
        {
            return;
        }

        OpenUrlWithNotice(YouTubeUrl.WatchUrl(id));
        ShowMainPage();
        RefreshShell();
    }

    private void OpenFolder_Click(object sender, RoutedEventArgs e)
    {
        using var dialog = new System.Windows.Forms.FolderBrowserDialog();
        if (dialog.ShowDialog(DialogOwner) == System.Windows.Forms.DialogResult.OK)
        {
            OpenFolderPage(dialog.SelectedPath);
        }
    }

    private void Exit_Click(object sender, RoutedEventArgs e) => Close();

    private void PlayPause_Click(object sender, RoutedEventArgs e) => _session.PlayPause();

    private void Stop_Click(object sender, RoutedEventArgs e) => _session.Stop();


    private void Prev_Click(object sender, RoutedEventArgs e) => _session.PlayPreviousEpisode();

    private void Next_Click(object sender, RoutedEventArgs e) => _session.PlayNextEpisode();

    private void CancelAutoNext_Click(object sender, RoutedEventArgs e) => CancelAutoNext();

    private void CancelAutoNext()
    {
        _session.CancelAutoNext();
        if (CancelAutoNextButton.IsKeyboardFocused)
        {
            // 취소 goes away with the countdown.
            FocusStage();
        }
    }

    private void SkipBack_Click(object sender, RoutedEventArgs e) => _session.SkipBack();

    private void SkipForward_Click(object sender, RoutedEventArgs e) => _session.SkipForward();



    private void Captions_Click(object sender, RoutedEventArgs e)
        => TogglePrimaryCaptions();

    private void TogglePrimaryCaptions()
    {
        _session.ToggleCaptions();
        _engine.SetPrimarySubtitleVisibility(_session.Shell.Transport.CaptionsOn);
        // Between two subtitle lines the toggle shows nothing on the picture, so say which way it went.
        _session.Shell.ClipBanner.Show(ClipBannerKind.Info,
            _session.Shell.Transport.CaptionsOn ? UiCopy.CaptionsShown : UiCopy.CaptionsHidden);
        RefreshShell();
    }

    private void SubtitlesMenu_Click(object sender, RoutedEventArgs e)
    {
        if (_session.Shell.Subtitles.Open)
        {
            _session.CloseSubtitleSheet();
        }
        else
        {
            ShowMainPage();
            _session.OpenSubtitleSheet();
        }

        RefreshShell();
    }

    private void HdrAuto_Click(object sender, RoutedEventArgs e)
    {
        _session.SetHdrMode(HdrMode.Auto);
        RefreshShell();
    }

    private void HdrOff_Click(object sender, RoutedEventArgs e)
    {
        _session.SetHdrMode(HdrMode.Off);
        RefreshShell();
    }

    private void PlayTo_Click(object sender, RoutedEventArgs e)
    {
        _session.TogglePlayTo();
        RefreshShell();
    }

    private void OverlayChrome_MouseDown(object sender, MouseButtonEventArgs e)
        => e.Handled = true;

    private void IgnoreChromeDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount >= 2)
        {
            e.Handled = true;
        }
    }

    private bool OriginatesOnTransportOrMenu(DependencyObject? source)
    {
        while (source is not null)
        {
            if (ReferenceEquals(source, TransportBar)
                || ReferenceEquals(source, QuickMenuButton)
                || ReferenceEquals(source, QuickMenuPanelControl)
                || source is ContextMenu
                || source is MenuItem
                || source is System.Windows.Controls.Menu)
            {
                return true;
            }

            source = source is Visual visual
                ? VisualTreeHelper.GetParent(visual)
                : LogicalTreeHelper.GetParent(source);
        }

        return false;
    }


    private void AutoNext_Click(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem item)
        {
            _session.AutoNext = item.IsChecked;
            RefreshShell();
        }
    }


    private void Fullscreen_Click(object sender, RoutedEventArgs e) => ToggleFullscreen();

    private void ToggleSidebar_Click(object sender, RoutedEventArgs e)
    {
        // The menu closes before its row is run and keeps nothing about how the row was chosen.
        var byMouse = sender is MenuItem ? InputManager.Current.MostRecentInputDevice is MouseDevice : _mouseDrivenChromeClick;
        if (byMouse)
        {
            _session.ToggleSidebar();
            RefreshShell();
        }
        else if (_session.Shell.Sidebar.Open)
        {
            CloseSidebarToStage();
        }
        else
        {
            OpenSidebarWithFocus();
        }
    }

    // A double-click leaves focus on the list row; the player takes it back so Space and the arrow keys act on playback again.
    // Enter in the list keeps focus there, so a keyboard user can go on down the list.
    private void Sidebar_Activate(object sender, MouseButtonEventArgs e)
    {
        // Only a row is a request to play: not its remove button, and not the scroll bar or the empty space, where the chosen row would start again.
        if (e.OriginalSource is not DependencyObject source || FindParent<Button>(source) is not null || FindParent<ListBoxItem>(source) is null)
        {
            return;
        }

        ActivateSidebarItem();
        Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(FocusStage));
    }

    private void Sidebar_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Delete && SidebarList.SelectedItem is ListBoxItem { Tag: { } tag })
        {
            // One press, one row: a key held too long must not empty the list.
            if (!e.IsRepeat)
            {
                var index = SidebarList.SelectedIndex;
                RemoveSidebarItem(tag);
                FocusSidebarRowNear(index);
            }

            e.Handled = true;
            return;
        }

        if (e.Key == Key.System && e.SystemKey is Key.Up or Key.Down)
        {
            MoveChosenEpisode(e.SystemKey == Key.Up ? -1 : 1);
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Enter)
        {
            ActivateSidebarItem();
            e.Handled = true;
        }
    }

    // Alt+Up / Alt+Down: dragging without a mouse, one row at a time. Nothing at either end, or on a row that is not an episode of the list.
    private void MoveChosenEpisode(int step)
    {
        var rows = SidebarList.Items.OfType<ListBoxItem>().Where(item => item.Tag is SeriesEpisode).ToList();
        var from = SidebarList.SelectedItem is ListBoxItem chosen ? rows.IndexOf(chosen) : -1;
        var to = from + step;
        if (from < 0 || to < 0 || to >= rows.Count)
        {
            return;
        }

        // The place is named by the row that follows it; going down that is the one after the row it passes.
        var before = rows.ElementAtOrDefault(step < 0 ? to : to + 1)?.Tag as SeriesEpisode;
        if (_session.MoveEpisode(((SeriesEpisode)rows[from].Tag).Path, before?.Path))
        {
            _sidebarKey = null;
            RefreshShell();
        }
    }

    private void ActivateSidebarItem()
    {
        if (SidebarList.SelectedItem is not ListBoxItem item)
        {
            return;
        }

        if (item.Tag is MediaIdentity source)
        {
            if (source.Kind == MediaSourceKind.LocalFile)
            {
                _session.Open(source.Path);
            }
            else
            {
                OpenUrlWithNotice(source.Path);
            }
            ShowMainPage();
        }
        else if (item.Tag is SeriesEpisode episode)
        {
            var owner = _session.Series.Shows.FirstOrDefault(show => show.Seasons
                .SelectMany(season => season.Episodes)
                .Any(candidate => string.Equals(candidate.Path, episode.Path, PathValidator.PathComparison)));
            // Scanning the folder again would bring removed rows back and forget a dragged order.
            if (owner is not null && !_session.FolderEpisodes.Any(listed => string.Equals(listed.Path, episode.Path, PathValidator.PathComparison)))
            {
                _session.TryOpenSeriesFolder(owner.RootPath);
            }
            _session.Open(episode.Path);
            ShowMainPage();
        }
        else if (item.Tag is SidebarResumeItem)
        {
            _session.ContinueWatching();
            ShowMainPage();
        }
        else if (item.Tag is SidebarSeriesItem series)
        {
            OpenFolderPage(series.FolderPath);
        }
    }

    // The series page only for a folder that opened; otherwise the reason is in the status line of the page that is showing.
    private void OpenFolderPage(string folder)
    {
        if (_session.TryOpenSeriesFolder(folder))
        {
            ShowSeriesPage();
            return;
        }

        _sidebarKey = null;
        ShowMainPage();
    }

    /// <summary>
    /// The sheets over the picture are not dimmed any more (a dim layer as big as the picture cannot be a popup), so a click on
    /// the picture outside them closes the clip and skip-seconds sheets, as a click on the dim used to.
    /// </summary>
    private bool CloseSheetFromPictureClick()
    {
        if (_session.Shell.Clip.Open)
        {
            _session.CloseClipSheet();
        }
        else if (_session.Shell.Jump.Open)
        {
            _session.CloseJumpSecondsSheet();
        }
        else
        {
            return false;
        }

        RefreshShell();
        return true;
    }

    private void Video_Click(object sender, MouseButtonEventArgs e)
    {
        var onTransportOrMenu = OriginatesOnTransportOrMenu(e.OriginalSource as DependencyObject);
        if (e.ClickCount >= 2)
        {
            DropPictureClick();
            if (FullscreenChromeController.ShouldToggleFromDoubleClick(
                    onVideoStage: !onTransportOrMenu,
                    onTransportOrMenu: onTransportOrMenu))
            {
                ToggleFullscreen();
            }

            e.Handled = true;
            return;
        }

        if (!onTransportOrMenu)
        {
            if (CloseSheetFromPictureClick())
            {
                return;
            }

            BeginPictureClick();
        }
    }

    /// <summary>A click on the picture that by now cannot be the first half of a double click. A running capture is not disturbed: the session ignores this then.</summary>
    private void PlayPauseFromPicture()
    {
        DropPictureClick();
        _session.PlayPause();
        RefreshShell();
    }

    private void SeekSlider_Committed(object sender, RoutedEventArgs e)
        => _session.SeekAbsolute(SeekSlider.Value);

    private void SyncVolumeUi()
    {
        _syncingVolumeUi = true;
        try
        {
            var volume = _session.Shell.Volume;
            VolumeSlider.Value = volume.Level;
            VolumePercent.Text = volume.PercentText + "%";
            VolumeIcon.Data = (Geometry)FindResource(volume.Muted ? "Material.VolumeOff"
                : volume.Level <= 0.5 ? "Material.VolumeDown" : "Material.VolumeUp");
            VolumeButton.ToolTip = volume.Muted ? "음소거 해제 (M) · 음량 (↑ ↓)" : "음소거 (M) · 음량 (↑ ↓)";
            System.Windows.Automation.AutomationProperties.SetItemStatus(VolumeButton, volume.Muted ? "음소거됨" : "소리 켜짐");
            System.Windows.Automation.AutomationProperties.SetItemStatus(VolumeSlider, volume.PercentText + "%");
            System.Windows.Automation.AutomationProperties.SetName(VolumeButton, volume.Muted ? "음소거 해제" : "음소거");
        }
        finally
        {
            _syncingVolumeUi = false;
        }
    }

    private void Volume_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_syncingVolumeUi || _session is null)
        {
            return;
        }

        _session.SetVolume(e.NewValue, showOsd: _compactTransport);
        VolumePercent.Text = _session.Shell.Volume.PercentText + "%";
        ShowFloatingVolume();
    }

    /// <summary>The floating controller has no room for the number, so the text over the picture says it, as it does for ↑ and ↓. A drag asks for every pixel; only another number is worth a refresh.</summary>
    private void ShowFloatingVolume()
    {
        if (OverlaySkip.Text != _session.Shell.OverlaySkip)
        {
            RefreshShell();
        }
    }

    private void VolumeButton_Click(object sender, RoutedEventArgs e)
    {
        _session.ToggleMute();
        SyncVolumeUi();
    }

    private void Volume_MouseWheel(object sender, MouseWheelEventArgs e)
    {
        _session.NudgeVolumeFromWheel(e.Delta > 0 ? 0.05 : -0.05, showOsd: _compactTransport);
        SyncVolumeUi();
        ShowFloatingVolume();
        e.Handled = true;
    }

    private void VolumeButton_RightClick(object sender, MouseButtonEventArgs e)
    {
        _session.SpeakerRightClick();
        e.Handled = true;
    }



    private void ToggleFullscreen()
    {
        if (_fullscreen)
        {
            ExitFullscreen();
        }
        else
        {
            EnterFullscreen();
        }
    }

    private void EnterFullscreen()
    {
        CloseQuickMenu();
        _windowedState = WindowState;
        _windowedStyle = WindowStyle;
        _windowedChrome = WindowChrome.GetWindowChrome(this);
        // Style first: with the custom chrome removed while the style is still SingleBorderWindow, the native (white) title bar shows for a moment.
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        WindowChrome.SetWindowChrome(this, null);
        WindowState = WindowState.Normal;
        WindowState = WindowState.Maximized;
        _fullscreen = true;
        _session.EnterFullscreen();
        _session.NoteActivity(DateTimeOffset.UtcNow);
        RefreshShell();
    }

    private void ExitFullscreen()
    {
        // Chrome first, while the style is still None: restoring the style without the custom chrome shows the native white title bar
        // until the chrome is back, and every extra state change is another non-client repaint.
        WindowChrome.SetWindowChrome(this, _windowedChrome);
        ResizeMode = ResizeMode.CanResize;
        WindowState = WindowState.Normal;
        WindowStyle = _windowedStyle;
        // Back to how it was: a window that was maximized before does not come back small. It passes through Normal, because a maximized
        // window that only gets its frame back would go on covering the taskbar.
        if (_windowedState == WindowState.Maximized)
        {
            WindowState = WindowState.Maximized;
        }

        _fullscreen = false;
        _session.ExitFullscreen();
        RefreshShell();
    }

    private bool PlaylistHasKeyboard
        => _session.Shell.Sidebar.Open && (SidebarPanel.IsKeyboardFocusWithin || SidebarToggle.IsKeyboardFocused);

    /// <summary>
    /// Esc closes what lies on top: a sheet, the playlist that has the keyboard, fullscreen. A job can be many minutes of work,
    /// so it is cancelled only when there is nothing left to close.
    /// </summary>
    private bool EscClosesSomething => AnySheetOpen() || PlaylistHasKeyboard || _fullscreen || SeriesPage.IsVisible;

    /// <summary>One press does one thing: held down, these would switch on and off many times a second. The arrows and the speed go on while they are held.</summary>
    private static bool ActsOncePerPress(Key key)
        => key is Key.Space or Key.Enter or Key.F11 or Key.M or Key.T or Key.P or Key.L or Key.V or Key.I or Key.O or Key.R;

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        // In 한글 mode Windows offers every letter to the input method first, and WPF then calls the key ImeProcessed. Nothing is typed in this
        // window, so the letter is a shortcut all the same; a key that is handled here does not reach the input method.
        if (e.Key == Key.ImeProcessed && e.ImeProcessedKey is not (Key.ImeProcessed or Key.None))
        {
            var typed = new KeyEventArgs(e.KeyboardDevice, e.InputSource, e.Timestamp, e.ImeProcessedKey) { RoutedEvent = e.RoutedEvent };
            OnPreviewKeyDown(sender, typed);
            e.Handled = typed.Handled;
            return;
        }

        // Arrow-key seeking must not wake the floating player; every other key still counts as activity.
        if (e.Key is not (Key.Left or Key.Right))
        {
            _session.NoteActivity(DateTimeOffset.UtcNow);
        }

        // One press of Esc ends one thing. Held down it went on from there: out of fullscreen, and then the running job.
        if (e.Key == Key.Escape && e.IsRepeat)
        {
            e.Handled = true;
            return;
        }

        // A button that has the keyboard is pressed once however long Enter or Space is held; a stepper goes on, as under the held mouse button.
        if (e.IsRepeat && e.Key is Key.Enter or Key.Space
            && Keyboard.FocusedElement is System.Windows.Controls.Primitives.ButtonBase pressedButton && !RepeatOnHold.IsAttached(pressedButton))
        {
            e.Handled = true;
            return;
        }

        if (QuickMenuPopup.IsOpen)
        {
            if (e.Key == Key.Escape)
            {
                CloseQuickMenu();
                e.Handled = true;
            }
            return;
        }
        // A capture is what the user is looking at: the first Esc stops only that, a summary or download behind it goes on.
        if (e.Key == Key.Escape && _session.IsCapturing)
        {
            _session.CancelCapture();
            e.Handled = true;
            return;
        }
        // The countdown runs out in seconds and says 취소 (Esc); a job behind it, or fullscreen, waits for the next Esc.
        if (e.Key == Key.Escape && _session.AutoNextOffer.Pending && !AnySheetOpen())
        {
            CancelAutoNext();
            e.Handled = true;
            return;
        }
        // A clip save shares the banner with a summary or download: Esc cancels the one whose text is showing and leaves the other running.
        if (e.Key == Key.Escape && ClipSaveTakesEsc() && (ClipSheetOfRunningSave || !EscClosesSomething))
        {
            CancelClipSave();
            e.Handled = true;
            return;
        }
        // The banner promises "취소는 Esc": before the floating controller, which would otherwise take the first Esc.
        if (e.Key == Key.Escape && (SummaryRunning || DownloadRunning) && !EscClosesSomething)
        {
            CancelSummary();
            CancelDownload();
            e.Handled = true;
            return;
        }
        if (e.Key == Key.Tab && Keyboard.Modifiers is ModifierKeys.None or ModifierKeys.Shift
            && EnterOverlayWithTab(Keyboard.Modifiers == ModifierKeys.Shift))
        {
            e.Handled = true;
            return;
        }
        if (e.Key == Key.Tab && Keyboard.Modifiers is ModifierKeys.None or ModifierKeys.Shift
            && TabThroughFloatingChrome(Keyboard.Modifiers == ModifierKeys.Shift))
        {
            e.Handled = true;
            return;
        }
        // Esc inside the floating controller or caption pill hands focus back to the window (the first Esc only; in fullscreen a second one leaves it).
        // Not while a sheet is open: a sheet opened from the menu leaves focus on the button that opened it, and Esc must close the sheet.
        if (e.Key == Key.Escape && FloatingChromeHasKeyboardFocus() && !AnySheetOpen())
        {
            FocusStage();
            e.Handled = true;
            return;
        }
        if (Keyboard.FocusedElement is GaugeSlider && e.Key is Key.Left or Key.Right or Key.Up or Key.Down
                or Key.Home or Key.End or Key.PageUp or Key.PageDown)
        {
            return;
        }
        if (Keyboard.FocusedElement is System.Windows.Controls.Primitives.ButtonBase && e.Key is Key.Enter or Key.Space)
        {
            return;
        }
        if (SidebarList.IsKeyboardFocusWithin && e.Key is Key.Enter or Key.Up or Key.Down or Key.Delete)
        {
            return;
        }
        if (SeriesPage.OwnsKey(e.Key))
        {
            return;
        }
        if (e.IsRepeat && ActsOncePerPress(e.Key))
        {
            e.Handled = true;
            return;
        }
        // In a sheet up and down go from row to row, round and round; the volume is for the player.
        if (e.Key is Key.Up or Key.Down && Keyboard.Modifiers == ModifierKeys.None && OpenSheet() is { IsKeyboardFocusWithin: true })
        {
            (Keyboard.FocusedElement as UIElement)?.MoveFocus(new TraversalRequest(e.Key == Key.Up ? FocusNavigationDirection.Up : FocusNavigationDirection.Down));
            e.Handled = true;
            return;
        }
        // F10 arrives as a system key; the Menu key and Shift+F10 are Windows' keys for the context menu.
        var pressed = e.Key == Key.System ? e.SystemKey : e.Key;
        if (!IsStageMenuKey(pressed))
        {
            // A release that never reached this window must not let a later F10 open the menu.
            _stageMenuKeyDown = false;
        }
        else
        {
            // Opened on key up: a menu opened on key down is closed again by the same key's release.
            _stageMenuKeyDown = true;
            e.Handled = true;
            return;
        }
        if (pressed == Key.F1 && Keyboard.Modifiers == ModifierKeys.None)
        {
            ShowShortcuts();
            e.Handled = true;
            return;
        }
        if (Keyboard.Modifiers == ModifierKeys.Control && e.Key is Key.O or Key.U)
        {
            if (e.Key == Key.O)
            {
                OpenFile_Click(this, new RoutedEventArgs());
            }
            else
            {
                OpenUrl_Click(this, new RoutedEventArgs());
            }

            e.Handled = true;
            return;
        }
        if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.Z
            && _session.CanUndoRemoval && _session.Shell.Sidebar.Open && _session.Shell.SidebarAvailable)
        {
            UndoPlaylistRemoval();
            e.Handled = true;
            return;
        }
        if ((Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control
            && (Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift
            && e.Key == Key.C)
        {
            OpenCaptureSheet();
            e.Handled = true;
            return;
        }

        if (_session.Shell.Clip.Open && Keyboard.Modifiers == ModifierKeys.None
            && (e.Key == Key.Enter || e.Key == Key.Space))
        {
            if (ClipSheetButtonFocused())
            {
                return;
            }

            if (e.Key == Key.Enter)
            {
                if (_session.Shell.Clip.CanSave)
                {
                    ClipSave_Click(this, new RoutedEventArgs());
                }
                else if (!_clipSaving)
                {
                    // 저장 is grey and says why only under the pointer.
                    _session.Shell.ClipBanner.Show(ClipBannerKind.Info, UiCopy.ClipSaveBlocked);
                    RefreshShell();
                }

                e.Handled = true;
                return;
            }
        }

        if (_session.Shell.Capture.Open && Keyboard.Modifiers == ModifierKeys.None)
        {
            if (e.Key == Key.Enter && !CaptureSheetButtonFocused())
            {
                CaptureStart_Click(this, new RoutedEventArgs());
                e.Handled = true;
                return;
            }

            if ((e.Key == Key.Enter || e.Key == Key.Space) && CaptureSheetButtonFocused())
            {
                return;
            }
        }

        if (e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.None)
        {
            if (_session.Shell.Jump.Open)
            {
                JumpSecondsConfirm_Click(this, new RoutedEventArgs());
                e.Handled = true;
                return;
            }

            // Its rows are the choice, so there is nothing to confirm: Enter goes in to them.
            if (_session.Shell.Subtitles.Open && EnterOverlayWithTab(backwards: false))
            {
                e.Handled = true;
                return;
            }
        }

        switch (e.Key)
        {
            case Key.Space:
                _session.PlayPause();
                e.Handled = true;
                break;
            case Key.Left:
                _session.SkipBack();
                e.Handled = true;
                break;
            case Key.Right:
                _session.SkipForward();
                e.Handled = true;
                break;
            case Key.Up when StageVolumeKeyAllowed():
                _session.NudgeVolumeBySteps(1);
                RefreshShell();
                e.Handled = true;
                break;
            case Key.Down when StageVolumeKeyAllowed():
                _session.NudgeVolumeBySteps(-1);
                RefreshShell();
                e.Handled = true;
                break;
            case Key.I:
                _session.SetInMark();
                RefreshShell();
                e.Handled = true;
                break;
            case Key.O:
                _session.SetOutMark();
                RefreshShell();
                e.Handled = true;
                break;
            case Key.R when StageVolumeKeyAllowed():
                if (!_session.Engine.IsOpen)
                {
                    ShowUnavailable("90도 회전", "rotate");
                    e.Handled = true;
                    break;
                }

                _session.RotateQuarterTurn();
                RefreshShell();
                e.Handled = true;
                break;
            case Key.Delete when Keyboard.Modifiers == ModifierKeys.None && _session.HasRange:
                _session.ClearRange();
                RefreshShell();
                e.Handled = true;
                break;
            case Key.L when Keyboard.Modifiers == ModifierKeys.None:
                if (!_session.Engine.IsOpen)
                {
                    ShowUnavailable("반복 재생", "repeat");
                    e.Handled = true;
                    break;
                }

                _session.TogglePlaybackLoop();
                RefreshShell();
                e.Handled = true;
                break;
            case Key.Escape when PlaylistHasKeyboard:
                CloseSidebarToStage();
                e.Handled = true;
                break;
            case Key.P when Keyboard.Modifiers == ModifierKeys.None:
                if (!_session.Shell.SidebarAvailable)
                {
                    _session.Shell.ClipBanner.Show(ClipBannerKind.Info, UiCopy.SidebarHiddenInFullscreen);
                    e.Handled = true;
                    break;
                }

                if (_session.Shell.Sidebar.Open && SidebarPanel.IsKeyboardFocusWithin)
                {
                    CloseSidebarToStage();
                }
                else
                {
                    OpenSidebarWithFocus();
                }

                e.Handled = true;
                break;
            case Key.Escape when _session.Shell.Clip.Open:
                _session.CloseClipSheet();
                RefreshShell();
                e.Handled = true;
                break;
            case Key.Escape when _session.Shell.Subtitles.Open:
                _session.CloseSubtitleSheet();
                RefreshShell();
                e.Handled = true;
                break;
            case Key.Escape when _session.Shell.Capture.Open:
                _session.CloseCaptureSheet();
                RefreshShell();
                e.Handled = true;
                break;
            case Key.Escape when _session.Shell.Jump.Open:
                _session.CloseJumpSecondsSheet();
                RefreshShell();
                e.Handled = true;
                break;
            case Key.Escape when SeriesPage.IsVisible:
                ShowMainPage();
                FocusStage();
                e.Handled = true;
                break;
            case Key.Escape when _fullscreen:
                ExitFullscreen();
                e.Handled = true;
                break;
            case Key.Enter when Keyboard.Modifiers == ModifierKeys.None:
            case Key.F11:
                ToggleFullscreen();
                e.Handled = true;
                break;
            case Key.T when Keyboard.Modifiers == ModifierKeys.None:
                ToggleAlwaysOnTop();
                e.Handled = true;
                break;
            case Key.M when Keyboard.Modifiers == ModifierKeys.None:
                _session.ToggleMute();
                RefreshShell();
                e.Handled = true;
                break;
            case Key.C when Keyboard.Modifiers == ModifierKeys.None
                         && SpeedKeys.Resolve("C", false, false, false) == SpeedKeys.Binding.Faster:
                _session.NudgeSpeed(1);
                RefreshShell();
                e.Handled = true;
                break;
            case Key.V when Keyboard.Modifiers == ModifierKeys.None
                         && SpeedKeys.Resolve("V", false, false, false) == SpeedKeys.Binding.Captions:
                if (_session.IsYouTube)
                {
                    _session.Shell.ClipBanner.Show(ClipBannerKind.Info, UiCopy.CaptionsNotOnYouTube);
                }
                else
                {
                    TogglePrimaryCaptions();
                }
                e.Handled = true;
                break;
            case Key.X when SpeedKeys.Resolve("X", false, false, false) == SpeedKeys.Binding.Slower
                            && Keyboard.Modifiers == ModifierKeys.None:
                _session.NudgeSpeed(-1);
                RefreshShell();
                e.Handled = true;
                break;
            case Key.Z when SpeedKeys.Resolve("Z", false, false, false) == SpeedKeys.Binding.Reset
                            && Keyboard.Modifiers == ModifierKeys.None:
                _session.ResetSpeed();
                RefreshShell();
                e.Handled = true;
                break;
        }
    }

    private void OnPreviewMouseMove(object sender, MouseEventArgs e)
        => _session.NoteActivity(DateTimeOffset.UtcNow);

    protected override void OnDrop(DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop)
            && e.Data.GetData(DataFormats.FileDrop) is string[] files)
        {
            // The window the files came from has the keyboard still. The controls and the notices over the picture show only while this one has it.
            Activate();
            OpenPaths(files);
        }
    }

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        CloseQuickMenu();
        CancelSummary();
        CancelDownload();
        _youTubeListSheet?.CancelExport();
        _closing = true;
        DropPictureClick();
        SetPointerHidden(false);
        _session.CancelCapture();
        // ffmpeg writes a clip under its final name, so an unfinished one left behind would pass for a saved clip.
        _clipRunner.Stop();
        // What was cancelled removes its unfinished files on its own thread; give it a moment before the process ends.
        Task[] ending = [_session.SaveTransfer ?? Task.CompletedTask, _downloadRun ?? Task.CompletedTask, _summaryRun ?? Task.CompletedTask, _clipRun ?? Task.CompletedTask, _youTubeListSheet?.ExportRun ?? Task.CompletedTask];
        Task.WhenAny(Task.WhenAll(ending), Task.Delay(TimeSpan.FromSeconds(2))).Wait();

        FullscreenTransportPopup.IsOpen = false;
        CaptionPopup.IsOpen = false;
        _session.Checkpoint("exit");
        _session.RememberVolume();
        // A very wide or tall video changed the height for itself only; the next start uses the one the person chose.
        var work = WorkArea();
        _session.Window.WorkArea = work;
        _session.RememberWindow(new WindowBounds(Left, Top, Width, Height).WithHeight(CanDragWindow && _chosenHeight > 0 ? _chosenHeight : Height, work));
        _engine.Dispose();
    }

}
