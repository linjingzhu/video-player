using System.IO;
using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using VideoPlayer.Core.Library;
using VideoPlayer.Core.Summary;
using VideoPlayer.App.Clip;
using Border = System.Windows.Controls.Border;
using Image = System.Windows.Controls.Image;

namespace VideoPlayer.App;

// The playlist's two views: names only (list) or a picture beside each name (thumbnails). The choice is a setting.
public partial class MainWindow
{
    private const double ThumbWidth = 96;
    private const double ThumbHeight = 54;

    // Pictures that were shown, so that a rebuilt list (another video, a moved or removed row) has them at once. The oldest go first.
    private const int KeptThumbnails = 120;
    private readonly Dictionary<(string Path, long Size), BitmapImage> _keptThumbnails = new();
    private readonly Queue<(string Path, long Size)> _keptThumbnailOrder = new();

    private ThumbnailStore? _thumbnails;

    private ThumbnailStore Thumbnails => _thumbnails ??= new ThumbnailStore(
        Path.Combine(_session.DataDirectory, "thumbnails"),
        FfmpegClipRunner.Find() is { } ffmpeg ? new FfmpegFrames(ToolProcess.Instance, ffmpeg, Path.GetTempPath()) : null,
        async (url, cancel) =>
        {
            // The shared client never times out; two answers that never come would stop every later picture.
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancel);
            limit.CancelAfter(TimeSpan.FromSeconds(20));
            using var response = await SummaryHttp.GetAsync(url, limit.Token);
            return response.IsSuccessStatusCode ? await response.Content.ReadAsByteArrayAsync(limit.Token) : null;
        });

    private void PlaylistView_Click(object sender, RoutedEventArgs e)
    {
        _session.PlaylistThumbnails = !_session.PlaylistThumbnails;
        _sidebarKey = null;
        RefreshShell();
    }

    /// <summary>The toggle shows the view it would switch to: the grid icon in list view, the list icon in thumbnail view.</summary>
    private void ApplyPlaylistViewToggle()
    {
        var thumbs = _session.PlaylistThumbnails;
        var tip = thumbs ? "목록 보기" : "썸네일 보기";
        PlaylistViewIcon.Data = (Geometry)FindResource(thumbs ? "Material.ViewList" : "Material.ViewModule");
        PlaylistViewToggle.ToolTip = tip;
        System.Windows.Automation.AutomationProperties.SetName(PlaylistViewToggle, tip);
    }

    /// <summary>
    /// The picture cell of a thumbnail row. A video fills in when its picture is ready; anything else keeps a quiet placeholder. The list
    /// makes a row when it is scrolled to, so the picture is asked for when the cell is loaded, and given up when the row goes.
    /// </summary>
    private FrameworkElement ThumbnailCell(string? mediaPath, long size, string placeholderIcon)
    {
        var picture = new Image { Stretch = Stretch.UniformToFill };
        var placeholder = new MaterialIcon
        {
            Data = (Geometry)FindResource(placeholderIcon),
            Width = 16,
            Height = 16,
            Foreground = Tokens.Brush("SkinASecondaryBrush"),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        var cell = new Border
        {
            Width = ThumbWidth,
            Height = ThumbHeight,
            CornerRadius = (CornerRadius)FindResource("RadiusControl"),
            Background = Tokens.Brush("SkinAPanelBrush"),
            // A corner radius alone does not round what lies inside: without this a picture is square beside round placeholders.
            Clip = new RectangleGeometry(new Rect(0, 0, ThumbWidth, ThumbHeight), ((CornerRadius)FindResource("RadiusControl")).TopLeft, ((CornerRadius)FindResource("RadiusControl")).TopLeft),
            VerticalAlignment = VerticalAlignment.Center,
            Child = new Grid { Children = { placeholder, picture } }
        };
        if (mediaPath is null)
        {
            return cell;
        }

        (string Path, long Size) key = (mediaPath, size);
        if (_keptThumbnails.TryGetValue(key, out var kept))
        {
            picture.Source = kept;
            placeholder.Visibility = Visibility.Collapsed;
            return cell;
        }

        CancellationTokenSource? loading = null;
        cell.Loaded += (_, _) =>
        {
            if (picture.Source is null && loading is null)
            {
                loading = new CancellationTokenSource();
                _ = LoadThumbnailAsync(key, picture, placeholder, loading.Token);
            }
        };
        cell.Unloaded += (_, _) =>
        {
            loading?.Cancel();
            loading = null;
        };
        return cell;
    }

    private async Task LoadThumbnailAsync((string Path, long Size) key, Image target, UIElement placeholder, CancellationToken cancel)
    {
        string? file;
        try
        {
            file = await Task.Run(() => Thumbnails.GetAsync(key.Path, cancel), cancel);
        }
        catch (Exception ex) when (ex is IOException or HttpRequestException or OperationCanceledException)
        {
            return;
        }

        if (file is null || cancel.IsCancellationRequested || !File.Exists(file))
        {
            return;
        }

        try
        {
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.DecodePixelWidth = (int)(ThumbWidth * 2);
            bitmap.UriSource = new Uri(file);
            bitmap.EndInit();
            bitmap.Freeze();
            KeepThumbnail(key, bitmap);
            target.Source = bitmap;
            placeholder.Visibility = Visibility.Collapsed;
        }
        catch (Exception ex) when (ex is IOException or FileFormatException or NotSupportedException or InvalidOperationException)
        {
            // A damaged picture file is left as the placeholder; it is made again after the file is removed.
        }
    }

    private void KeepThumbnail((string Path, long Size) key, BitmapImage picture)
    {
        if (!_keptThumbnails.TryAdd(key, picture))
        {
            return;
        }

        _keptThumbnailOrder.Enqueue(key);
        if (_keptThumbnailOrder.Count > KeptThumbnails)
        {
            _keptThumbnails.Remove(_keptThumbnailOrder.Dequeue());
        }
    }
}
