using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using VideoPlayer.Core.Playback;
using VideoPlayer.Core.Safety;

namespace VideoPlayer.App;

/// <summary>
/// Paste YouTube links, see the saved list, and pick a video to play. Playlist expansion runs
/// off the UI thread; the session's list is only changed on the UI thread afterwards.
/// </summary>
public partial class YouTubeListSheet : Window
{
    private readonly PlaybackSession _session;
    private readonly string? _ytdlpPath;
    private bool _busy;

    public YouTubeListSheet(PlaybackSession session, string? ytdlpPath)
    {
        _session = session;
        _ytdlpPath = ytdlpPath;
        InitializeComponent();
        Loaded += (_, _) =>
        {
            PrefillFromClipboard();
            RefreshList();
            LinkBox.Focus();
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
            if (!YouTubeLinks.Scan(text).IsEmpty)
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
        var items = _session.YouTubeList.Items
            .Select((item, index) => new Row(item.Id, $"{index + 1}. {FileNameSanitizer.ForDisplay(item.Title)}"))
            .ToList();
        ItemList.ItemsSource = items;
        EmptyText.Visibility = items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        SummaryText.Text = $"저장된 영상 {items.Count}개";
        ClearButton.IsEnabled = items.Count > 0 && !_busy;
    }

    private void LinkBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        Placeholder.Visibility = string.IsNullOrEmpty(LinkBox.Text) ? Visibility.Visible : Visibility.Collapsed;
        var count = YouTubeLinks.Scan(LinkBox.Text).Entries.Count;
        CountText.Text = $"링크 {count}개";
        AddButton.IsEnabled = count > 0 && !_busy;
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

        _busy = true;
        AddButton.IsEnabled = false;
        ClearButton.IsEnabled = false;
        StatusText.Text = scan.PlaylistUrls.Count > 0 ? "재생목록을 불러오는 중…" : "";
        try
        {
            var process = await Task.Run(() => PrefetchPlaylists(text));
            var result = _session.AddYouTubeLinks(text, _ytdlpPath, process);
            StatusText.Text = result.Success
                ? $"{result.Added}개를 목록에 추가했습니다." + (result.Status.Length > 0 ? " " + result.Status : "")
                : result.Status;
            if (result.Success)
            {
                LinkBox.Clear();
            }
        }
        finally
        {
            _busy = false;
            RefreshList();
            LinkBox_TextChanged(LinkBox, null!);
        }
    }

    // Runs yt-dlp for the playlist links against a scratch store so the real list is not touched
    // from this worker thread, and remembers each answer for the UI-thread pass.
    private IYouTubeTextProcess PrefetchPlaylists(string text)
    {
        var recorder = new RecordingProcess(YouTubeListSave.Process);
        YouTubeListSave.AddLinks(new YouTubeListStore(), text, _ytdlpPath, recorder);
        return recorder;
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
            StatusText.Text = "목록에서 뺐습니다.";
            RefreshList();
        }
    }

    private void Clear_Click(object sender, RoutedEventArgs e)
    {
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

    private sealed record Row(string Id, string Title);

    private sealed class RecordingProcess(IYouTubeTextProcess inner) : IYouTubeTextProcess
    {
        private readonly Dictionary<string, (int ExitCode, string Output)> _answers = new(StringComparer.Ordinal);

        public (int ExitCode, string Output) Run(string executable, IReadOnlyList<string> arguments)
        {
            var key = string.Join('\n', arguments);
            if (_answers.TryGetValue(key, out var known))
            {
                return known;
            }

            var answer = inner.Run(executable, arguments);
            _answers[key] = answer;
            return answer;
        }
    }
}
