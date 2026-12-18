using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using VideoPlayer.Core.Playback;
using VideoPlayer.Core.Safety;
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

    private readonly PlaybackSession _session;
    private readonly string? _ytdlpPath;
    private bool _busy;
    private string? _exportFolder;
    private bool _clearArmed;
    private bool _closed;
    private bool _fillingTitles;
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
        RefreshList();
    }

    /// <summary>The video the user chose to play, or null when the sheet was just closed.</summary>
    public string? PlayId { get; private set; }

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

    private void RefreshList()
    {
        var focused = FocusedRowButton();
        var items = _session.YouTubeList.Items
            .Select((item, index) => new Row(item.Id, $"{index + 1}. {FileNameSanitizer.ForDisplay(item.Title)}"))
            .ToList();
        ItemList.ItemsSource = items;
        // Later than the input queue: when the focused button is removed WPF re-checks focus there and would move it to the window again.
        if (focused is not null)
        {
            Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background, new Action(() => RestoreRowFocus(focused)));
        }

        EmptyText.Visibility = items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        SummaryText.Text = $"저장된 영상 {items.Count}개";
        ClearButton.IsEnabled = items.Count > 0 && !_busy;
        ExportButton.IsEnabled = items.Count > 0 && !_busy;
        if (items.Count == 0)
        {
            _clearArmed = false;
        }
    }

    // The list is rebuilt whenever a title arrives or a row is removed, which throws away the buttons. Keyboard focus on one of them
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
        target?.Focus();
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
        StatusText.Text = count == 0 && !string.IsNullOrWhiteSpace(LinkBox.Text) ? YouTubeListSave.NoLinkHint : "";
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
            StatusText.Text = YouTubeListSave.NoLinks;
            return;
        }

        _clearArmed = false;
        _busy = true;
        StatusText.ToolTip = null;
        OpenFolderButton.Visibility = Visibility.Collapsed;
        AddButton.IsEnabled = false;
        ClearButton.IsEnabled = false;
        ExportButton.IsEnabled = false;
        LinkBox.IsReadOnly = true;
        StatusText.Text = scan.PlaylistUrls.Count > 0 ? "재생목록을 불러오는 중…" : "";
        try
        {
            var process = await Task.Run(() => PrefetchPlaylists(text));
            var result = _session.AddYouTubeLinks(text, _ytdlpPath, process);
            StatusText.Text = result.Success && result.Added > 0
                ? $"{result.Added}개를 목록에 추가했습니다." + (result.Status.Length > 0 ? " " + result.Status : "")
                : result.Status;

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
        if (_fillingTitles || string.IsNullOrWhiteSpace(_ytdlpPath))
        {
            return;
        }

        var ids = _session.YouTubeList.Items.Where(item => item.Title == item.Id).Select(item => item.Id).ToList();
        if (ids.Count == 0)
        {
            return;
        }

        _fillingTitles = true;
        try
        {
            using var gate = new SemaphoreSlim(TitleLookupsAtOnce);
            var lookups = ids.Select(async id =>
            {
                await gate.WaitAsync();
                try
                {
                    if (_closed)
                    {
                        return;
                    }

                    var title = await Task.Run(() => YouTubeListSave.ResolveTitle(id, _ytdlpPath, YouTubeListSave.Process));
                    if (title is not null && !_closed && _session.ApplyYouTubeTitle(id, title))
                    {
                        RefreshList();
                    }
                }
                finally
                {
                    gate.Release();
                }
            });
            await Task.WhenAll(lookups);
        }
        finally
        {
            _fillingTitles = false;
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
            StatusText.Text = UiCopy.YtDlpRequired;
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

        _clearArmed = false;
        _busy = true;
        StatusText.ToolTip = null;
        OpenFolderButton.Visibility = Visibility.Collapsed;
        AddButton.IsEnabled = false;
        ClearButton.IsEnabled = false;
        ExportButton.IsEnabled = false;
        StatusText.Text = $"텍스트 저장 중… 0/{ids.Count}";
        try
        {
            var exporter = new SubtitleExporter(YtDlpProcessRunner.Instance, _ytdlpPath);
            var results = await SubtitleBatch.RunAsync(
                ids,
                exporter,
                picker.SelectedPath,
                (done, total) => Dispatcher.BeginInvoke(() =>
                {
                    if (!_closed)
                    {
                        StatusText.Text = $"텍스트 저장 중… {done}/{total}";
                    }
                }),
                _cancel.Token);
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
                StatusText.Text = $"{saved}개를 '{folderName}' 폴더에 저장했습니다.";
                StatusText.ToolTip = null;
            }
            else
            {
                var titles = _session.YouTubeList.Items.ToDictionary(item => item.Id, item => item.Title);
                var detail = string.Join("\n", failed.Select(item =>
                    $"· {(titles.TryGetValue(item.Id, out var title) ? title : item.Id)} — {item.Result.Status}"));
                // The reason is on screen, not only in the tooltip: a video without captions is not a program error.
                StatusText.Text = $"{saved}개 저장, {failed.Count}개 실패 ('{folderName}' 폴더)\n"
                    + string.Join("\n", failed.Take(3).Select(item =>
                        $"· {(titles.TryGetValue(item.Id, out var title) ? title : item.Id)} — {item.Result.Status}"))
                    + (failed.Count > 3 ? $"\n… 외 {failed.Count - 3}개" : "");
                StatusText.ToolTip = detail;
            }
        }
        catch (OperationCanceledException)
        {
            // The sheet was closed while videos were still queued.
        }
        finally
        {
            _busy = false;
            if (!_closed)
            {
                RefreshList();
                RefreshLinkCount();
            }
        }
    }

    private void OpenFolder_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrEmpty(_exportFolder) || !System.IO.Directory.Exists(_exportFolder))
        {
            StatusText.Text = "저장한 폴더를 찾을 수 없습니다.";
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
            _clearArmed = false;
            StatusText.Text = "목록에서 뺐습니다.";
            RefreshList();
        }
    }

    // Emptying the list cannot be undone, so the first press only asks and the second one does it.
    private void Clear_Click(object sender, RoutedEventArgs e)
    {
        if (!_clearArmed)
        {
            _clearArmed = true;
            StatusText.Text = "한 번 더 누르면 저장된 영상 전체가 지워집니다.";
            return;
        }

        _clearArmed = false;
        _session.ClearYouTubeList();
        StatusText.Text = "목록을 비웠습니다.";
        RefreshList();
    }

    private void Close_Click(object sender, RoutedEventArgs e) => DialogResult = false;

    private void Title_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed)
        {
            DragMove();
        }
    }

    // ToString is what assistive technology reads for a row.
    private sealed record Row(string Id, string Title)
    {
        public override string ToString() => Title;
    }

    private sealed class Win32Owner(IntPtr handle) : System.Windows.Forms.IWin32Window
    {
        public IntPtr Handle { get; } = handle;
    }
}
