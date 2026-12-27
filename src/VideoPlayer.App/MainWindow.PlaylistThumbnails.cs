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

    /// <summary>The picture cell of a thumbnail row. A video fills in when its picture is ready; anything else keeps a quiet placeholder.</summary>
    private FrameworkElement ThumbnailCell(string? mediaPath, string placeholderIcon)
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
            ClipToBounds = true,
            VerticalAlignment = VerticalAlignment.Center,
            Child = new Grid { Children = { placeholder, picture } }
        };
        if (mediaPath is not null)
        {
            _ = LoadThumbnailAsync(mediaPath, picture, placeholder);
        }

        return cell;
    }

    private async Task LoadThumbnailAsync(string mediaPath, Image target, UIElement placeholder)
    {
        string? file;
        try
        {
            file = await Task.Run(() => Thumbnails.GetAsync(mediaPath, CancellationToken.None));
        }
        catch (Exception ex) when (ex is IOException or HttpRequestException or OperationCanceledException)
        {
            return;
        }

        if (file is null || !File.Exists(file))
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
            target.Source = bitmap;
            placeholder.Visibility = Visibility.Collapsed;
        }
        catch (Exception ex) when (ex is IOException or NotSupportedException or InvalidOperationException)
        {
            // A damaged picture file is left as the placeholder; it is made again after the file is removed.
        }
    }
}
