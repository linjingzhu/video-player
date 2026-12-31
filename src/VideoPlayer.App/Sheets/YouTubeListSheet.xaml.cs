using System.ComponentModel;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Input;
using VideoPlayer.Core.Playback;
using VideoPlayer.Core.Shell;
using VideoPlayer.Core.Transcripts;

namespace VideoPlayer.App;

/// <summary>
/// Paste YouTube links, see the saved list, and pick a video to play. yt-dlp runs off the UI thread;
/// the session's list is only changed on the UI thread afterwards.
/// </summary>
public partial class YouTubeListSheet : Window
{
    private const int MaxClipboardCharacters = 20_000;
    private const int TitleLookupsAtOnce = 3;
    private const string ClearQuestion = "한 번 더 누르면 유튜브 목록이 비워집니다. 되돌릴 수 없습니다.";
    private const string CloseQuestion = "저장 중입니다. 한 번 더 닫으면 중단합니다.";

    private readonly PlaybackSession _session;
    private readonly string? _ytdlpPath;
    private bool _busy;
    private string? _exportFolder;
    private bool _clearArmed;
    private bool _exporting;
    private bool _closeAsked;
    private bool _closed;
    private bool _fillingTitles;
    private readonly HashSet<string> _titleTried = new(StringComparer.Ordinal);
    private readonly CancellationTokenSource _cancel = new();

    public YouTubeListSheet(PlaybackSession session, string? ytdlpPath)
    {
        _session = session;
        _ytdlpPath = ytdlpPath;
        InitializeComponent();
        Loaded += (_, _) =>
        {
            PrefillFromClipboard();
            LinkBox.Focus();
            _ = FillTitlesAsync();
        };
        Closed += (_, _) =>
        {
            _closed = true;
            _cancel.Cancel();
        };
        // Whoever goes on to something else (a row, the link box, another window) did not mean to empty the list.
        ClearButton.LostKeyboardFocus += (_, _) =>
        {
            if (_clearArmed)
            {
                Say("");
            }
        };
        RefreshList();
    }

    /// <summary>The video the user chose to play, or null when the sheet was just closed.</summary>
    public string? PlayId { get; private set; }

    /// <summary>The last text export, null when there was none. Cancelled, it is over once its yt-dlp programs and their files are gone.</summary>
    internal Task? ExportRun { get; private set; }

    internal void CancelExport() => _cancel.Cancel();

    /// <summary>
    /// The line under the list; everything the sheet says goes through here. A new message takes the place of the question of 목록 비우기,
    /// so the next press asks again: the list is only emptied while the question can be read.
    /// </summary>
    private void Say(string text, string? detail = null)
    {
        _clearArmed = false;
        if (_closed)
        {
            return;
        }

        StatusText.Text = text;
        StatusText.ToolTip = detail;
        if (text.Length > 0)
        {
            AutomationPeer? peer = UIElementAutomationPeer.CreatePeerForElement(StatusText);
            peer?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
        }
    }

    private void PrefillFromClipboard()
    {
        try
        {
            if (!string.IsNullOrEmpty(LinkBox.Text) || !Clipboard.ContainsText())
            {
                return;
            }

            var text = Clipboard.GetText();
            if (text.Length <= MaxClipboardCharacters && !YouTubeLinks.Scan(text).IsEmpty)
            {
                LinkBox.Text = text;
                LinkBox.CaretIndex = text.Length;
            }
        }
        catch (System.Runtime.InteropServices.ExternalException)
        {
            // Another program holds the clipboard; the box simply stays empty.
        }
    }

    // The video that carries the mark 재생 중. The player goes on under this window, also to the next video of the list.
    private string? _playing;

    internal void FollowPlayer()
    {
        if (IsVisible && YouTubeUrl.TryGetVideoId(_session.Current?.Path) != _playing)
        {
            RefreshList();
        }
    }

    private void RefreshList()
    {
        var focused = FocusedRowButton();
        _playing = YouTubeUrl.TryGetVideoId(_session.Current?.Path);
        var items = _session.YouTubeList.Items
            .Select((item, index) => new Row(item.Id, RowText(item, index), item.Id == _playing))
            .ToList();
        ItemList.ItemsSource = items;
        // Later than the input queue: when the focused button is removed WPF re-checks focus there and would move it to the window again.
        if (focused is not null)
        {
            Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background, new Action(() => RestoreRowFocus(focused)));
        }

        EmptyText.Visibility = items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        SummaryText.Text = YouTubeListSave.CountLabel(items.Count);
        ClearButton.IsEnabled = items.Count > 0 && !_busy;
        ExportButton.IsEnabled = items.Count > 0 && !_busy;
    }

    private string RowText(YouTubeListItem item, int index) => $"{index + 1}. {YouTubeListSave.DisplayTitle(item, AwaitsTitle(item))}";

    private bool AwaitsTitle(YouTubeListItem item)
        => item.Title == item.Id && !string.IsNullOrWhiteSpace(_ytdlpPath) && !_titleTried.Contains(item.Id);

    /// <summary>Titles arrive one by one, so only the texts change: rebuilding the rows each time would swallow a click that lands in between.</summary>
    private void RefreshTitles()
    {
        var items = _session.YouTubeList.Items;
        if (ItemList.ItemsSource is not List<Row> rows || !rows.Select(row => row.Id).SequenceEqual(items.Select(item => item.Id)))
        {
            RefreshList();
            return;
        }

        for (var i = 0; i < rows.Count; i++)
        {
            rows[i].Title = RowText(items[i], i);
        }
    }

    // The list is rebuilt whenever rows are added or removed, which throws away the buttons. Keyboard focus on one of them
    // went with it, so Tab fell back to the window and started over (a real-app evaluator never got past the first row).
    // Put focus back on the same button of the same video, or on the same place in the list when that video is gone.
    private (string Id, string Tip, int Place)? FocusedRowButton()
    {
        // The logical focus of this window, which holds even while the window is not the foreground one.
        if (FocusManager.GetFocusedElement(this) is not Button { Tag: string id, ToolTip: string tip } button || !ItemList.IsAncestorOf(button))
        {
            return null;
        }

        var place = RowButtons().Where(other => tip.Equals(other.ToolTip as string, StringComparison.Ordinal)).ToList().IndexOf(button);
        return (id, tip, Math.Max(0, place));
    }

    private void RestoreRowFocus((string Id, string Tip, int Place)? focused)
    {
        if (focused is not { } wanted || _closed)
        {
            return;
        }

        ItemList.UpdateLayout();
        var sameKind = RowButtons().Where(button => wanted.Tip.Equals(button.ToolTip as string, StringComparison.Ordinal)).ToList();
        var target = sameKind.FirstOrDefault(button => wanted.Id.Equals(button.Tag as string, StringComparison.Ordinal))
                     ?? (sameKind.Count > 0 ? sameKind[Math.Min(wanted.Place, sameKind.Count - 1)] : null);
        if (target is null)
        {
            // The last video is gone, and its buttons with it.
            LinkBox.Focus();
            return;
        }

        target.Focus();
    }

    private IEnumerable<Button> RowButtons()
    {
        var found = new List<Button>();
        void Walk(DependencyObject parent)
        {
            for (var i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(parent); i++)
            {
                var child = System.Windows.Media.VisualTreeHelper.GetChild(parent, i);
                if (child is Button { Tag: string } button)
                {
                    found.Add(button);
                }

                Walk(child);
            }
        }

        Walk(ItemList);
        return found;
    }

    private void LinkBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        var count = RefreshLinkCount();
        if (_busy)
        {
            return;
        }

        // Typing replaces an older result; text without any link says what is expected.
        var hint = count == 0 && !string.IsNullOrWhiteSpace(LinkBox.Text) ? YouTubeListSave.NoLinkHint : "";
        if (StatusText.Text != hint)
        {
            Say(hint);
        }
    }

    private int RefreshLinkCount()
    {
        Placeholder.Visibility = string.IsNullOrEmpty(LinkBox.Text) ? Visibility.Visible : Visibility.Collapsed;
        var count = YouTubeLinks.Scan(LinkBox.Text).Entries.Count;
        CountText.Text = $"링크 {count}개";
        AddButton.IsEnabled = count > 0 && !_busy;
        return count;
    }

    private async void Add_Click(object sender, RoutedEventArgs e)
    {
        if (_busy)
        {
            return;
        }

        var text = LinkBox.Text;
        var scan = YouTubeLinks.Scan(text);
        if (scan.IsEmpty)
        {
            Say(YouTubeListSave.NoLinks);
            return;
        }

        _busy = true;
        LockButtons();
        LinkBox.IsReadOnly = true;
        Say(scan.PlaylistUrls.Count > 0 ? "재생목록을 불러오는 중…" : "");
        try
        {
            var process = await Task.Run(() => PrefetchPlaylists(text));
            var result = _session.AddYouTubeLinks(text, _ytdlpPath, process);
            Say(result.Success && result.Added > 0
                ? $"{result.Added}개를 목록에 추가했습니다." + (result.Status.Length > 0 ? " " + result.Status : "")
                : result.Status);

            // A partly failed paste keeps its text so the failed link can be fixed and tried again; links already listed are not a failure.
            if (result.Success && (result.Status.Length == 0 || YouTubeListSave.IsDuplicateNote(result.Status)))
            {
                LinkBox.Clear();
            }
        }
        finally
        {
            _busy = false;
            LinkBox.IsReadOnly = false;
            RefreshList();
            RefreshLinkCount();
        }

        await FillTitlesAsync();
    }

    private void LockButtons()
    {
        OpenFolderButton.Visibility = Visibility.Collapsed;
        // The pressed button turns grey with the others. Its keyboard focus would fall back to the window, and Tab would start over.
        LinkBox.Focus();
        AddButton.IsEnabled = false;
        ClearButton.IsEnabled = false;
        ExportButton.IsEnabled = false;
    }

    // Runs yt-dlp for the playlist links against a scratch store so the real list is not touched
    // from this worker thread, and remembers each answer for the UI-thread pass.
    private RecordingYouTubeProcess PrefetchPlaylists(string text)
    {
        var recorder = new RecordingYouTubeProcess(YouTubeListSave.Process);
        YouTubeListSave.AddLinks(new YouTubeListStore(), text, _ytdlpPath, recorder);
        return recorder;
    }

    // Pasted single videos start with their id as the title. This looks the real titles up in the
    // background, a few at a time, and applies each one on the UI thread.
    private async Task FillTitlesAsync()
    {
        if (_fillingTitles)
        {
            return;
        }

        _fillingTitles = true;
        try
        {
            using var gate = new SemaphoreSlim(TitleLookupsAtOnce);
            // Links that are added while titles load are still waiting after this round; each video is tried once.
            while (!_closed && _session.YouTubeList.Items.Where(AwaitsTitle).Select(item => item.Id).ToList() is { Count: > 0 } ids)
            {
                await Task.WhenAll(ids.Select(id => FillTitleAsync(id, gate)));
            }
        }
        finally
        {
            _fillingTitles = false;
        }
    }

    private async Task FillTitleAsync(string id, SemaphoreSlim gate)
    {
        await gate.WaitAsync();
        try
        {
            // Closed, or taken off the list while it waited.
            if (_closed || !_session.YouTubeList.Items.Any(item => item.Id == id))
            {
                return;
            }

            var title = await Task.Run(() => YouTubeListSave.ResolveTitle(id, _ytdlpPath, YouTubeListSave.Process));
            if (_closed)
            {
                return;
            }

            if (title is null)
            {
                _titleTried.Add(id);
            }
            else
            {
                _session.ApplyYouTubeTitle(id, title);
            }

            RefreshTitles();
        }
        finally
        {
            gate.Release();
        }
    }

    // Saves each listed video's subtitles as a .txt in a folder the user picks.
    private async void Export_Click(object sender, RoutedEventArgs e)
    {
        var ids = _session.YouTubeList.Items.Select(item => item.Id).ToList();
        if (_busy || ids.Count == 0)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(_ytdlpPath))
        {
            Say(UiCopy.YtDlpRequired);
            return;
        }

        using var picker = new System.Windows.Forms.FolderBrowserDialog
        {
            Description = "텍스트 파일을 저장할 폴더",
            UseDescriptionForTitle = true,
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)
        };
        if (picker.ShowDialog(new Win32Owner(new System.Windows.Interop.WindowInteropHelper(this).Handle)) != System.Windows.Forms.DialogResult.OK)
        {
            return;
        }

        _busy = true;
        _exporting = true;
        _closeAsked = false;
        LockButtons();
        Say(ExportText(0, ids.Count));
        try
        {
            var exporter = new SubtitleExporter(YtDlpProcessRunner.Instance, _ytdlpPath);
            var run = SubtitleBatch.RunAsync(
                ids,
                exporter,
                picker.SelectedPath,
                (done, total) => Dispatcher.BeginInvoke(() =>
                {
                    // Not through Say: a screen reader would read out every single count.
                    if (!_closed)
                    {
                        StatusText.Text = ExportText(done, total);
                    }
                }),
                _cancel.Token);
            ExportRun = run;
            var results = await run;
            var saved = results.Count(item => item.Result.Success);
            var failed = results.Where(item => !item.Result.Success).ToList();
            var folderName = System.IO.Path.GetFileName(picker.SelectedPath.TrimEnd('\\', '/'));
            if (string.IsNullOrEmpty(folderName))
            {
                folderName = picker.SelectedPath;
            }

            _exportFolder = picker.SelectedPath;
            OpenFolderButton.Visibility = saved > 0 ? Visibility.Visible : Visibility.Collapsed;
            if (failed.Count == 0)
            {
                Say($"{saved}개를 '{folderName}' 폴더에 저장했습니다.");
            }
            else
            {
                var titles = _session.YouTubeList.Items.ToDictionary(item => item.Id, item => item.Title);
                var detail = string.Join("\n", failed.Select(item =>
                    $"· {(titles.TryGetValue(item.Id, out var title) ? title : item.Id)} — {item.Result.Status}"));
                // The reason is on screen, not only in the tooltip: a video without captions is not a program error.
                Say(
                    $"{saved}개 저장, {failed.Count}개 실패 ('{folderName}' 폴더)\n"
                    + string.Join("\n", failed.Take(3).Select(item =>
                        $"· {(titles.TryGetValue(item.Id, out var title) ? title : item.Id)} — {item.Result.Status}"))
                    + (failed.Count > 3 ? $"\n… 외 {failed.Count - 3}개" : ""),
                    detail);
            }
        }
        catch (OperationCanceledException)
        {
            // The sheet or the player was closed. What was saved until then stays, of the other videos nothing is left.
        }
        finally
        {
            _busy = false;
            _exporting = false;
            if (!_closed)
            {
                RefreshList();
                RefreshLinkCount();
            }
        }
    }

    // Once the question about closing was asked it stays on screen: the next attempt does close.
    private string ExportText(int done, int total)
        => _closeAsked ? $"{CloseQuestion} ({done}/{total})" : $"텍스트 저장 중… {done}/{total} · 창을 닫으면 중단됩니다";

    private void OpenFolder_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrEmpty(_exportFolder) || !System.IO.Directory.Exists(_exportFolder))
        {
            Say("저장한 폴더를 찾을 수 없습니다.");
            return;
        }

        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe", $"\"{_exportFolder}\"") { UseShellExecute = true });
    }

    private void Play_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string { Length: > 0 } id })
        {
            PlayId = id;
            DialogResult = true;
        }
    }

    private void Remove_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string { Length: > 0 } id } && _session.RemoveYouTubeListItem(id))
        {
            // Added once more, its title may be looked up once more.
            _titleTried.Remove(id);
            Say("목록에서 뺐습니다.");
            RefreshList();
        }
    }

    // Emptying the list cannot be undone, so the first press only asks and the second one does it.
    private void Clear_Click(object sender, RoutedEventArgs e)
    {
        if (!_clearArmed)
        {
            Say(ClearQuestion);
            _clearArmed = true;
            return;
        }

        _session.ClearYouTubeList();
        _titleTried.Clear();
        Say("목록을 비웠습니다.");
        // This button turns grey with the empty list.
        LinkBox.Focus();
        RefreshList();
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    // The X is not an IsCancel button: that one closes for the click and once more for being the cancel button, and so answers the question itself.
    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        // A key that is held down repeats; Windows closes for every repeated Alt+F4, and a button takes every repeated Enter for a press.
        // That would answer the questions of this sheet or take one row after the other off the list.
        if (e.IsRepeat && (e.Key == Key.Escape || e.SystemKey == Key.F4 || (e.Key == Key.Enter && e.OriginalSource is Button)))
        {
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            e.Handled = true;
            Close();
        }
    }

    // Closing the sheet ends a text export, so the first attempt only asks: 닫기, the X, Esc, Alt+F4 and 재생 all come through here.
    // WPF ignores the refusal when the player itself or the whole application closes, so leaving is never held up.
    protected override void OnClosing(CancelEventArgs e)
    {
        if (_exporting && !_closeAsked)
        {
            _closeAsked = true;
            Say(CloseQuestion);
            e.Cancel = true;
        }

        base.OnClosing(e);
    }

    private void Title_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed)
        {
            DragMove();
        }
    }

    // ToString is what assistive technology reads for a row.
    private sealed class Row(string id, string title, bool playing) : INotifyPropertyChanged
    {
        private string _title = title;

        public event PropertyChangedEventHandler? PropertyChanged;

        public string Id { get; } = id;

        /// <summary>The video that is open in the player, marked as in the playlist beside the picture.</summary>
        public string State { get; } = playing ? UiCopy.NowPlaying : "";

        public FontWeight Weight { get; } = playing ? FontWeights.SemiBold : FontWeights.Normal;

        public string Title
        {
            get => _title;
            set
            {
                if (_title != value)
                {
                    _title = value;
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Title)));
                }
            }
        }

        public override string ToString() => State.Length > 0 ? $"{State} · {Title}" : Title;
    }

    private sealed class Win32Owner(IntPtr handle) : System.Windows.Forms.IWin32Window
    {
        public IntPtr Handle { get; } = handle;
    }
}
