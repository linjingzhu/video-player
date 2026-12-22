using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media.Imaging;
using VideoPlayer.Core.Capture;
using VideoPlayer.Core.Shell;
using Path = System.IO.Path;

namespace VideoPlayer.App;

// 스크린샷: the controller's camera button. One JPG in Downloads, and the same picture on the clipboard.
public partial class MainWindow
{
    private bool _snapshotBusy;

    private void UpdateSnapshotButton() => SnapshotButton.IsEnabled = _session.CanSnapshot;

    private async void Snapshot_Click(object sender, RoutedEventArgs e)
    {
        if (_snapshotBusy)
        {
            return;
        }

        _snapshotBusy = true;
        try
        {
            var path = _session.TakeSnapshot(Path.Combine(DownloadsFolder(), Snapshot.FolderName), DateTime.Now);
            if (path is not null)
            {
                // Decoding a 4K picture takes a while; only the clipboard itself needs this thread.
                var picture = await Task.Run(() => LoadPicture(path));
                if (_closing)
                {
                    return;
                }

                _session.ShowSnapshotSaved(path, copied: picture is not null && CopyPicture(picture));
            }

            RefreshShell();
        }
        finally
        {
            _snapshotBusy = false;
        }
    }

    private static BitmapSource? LoadPicture(string path)
    {
        try
        {
            using var file = File.OpenRead(path);
            // Not a BitmapFrame: one decoded on this worker thread reaches the clipboard as an empty bitmap, without an error.
            var picture = new BitmapImage();
            picture.BeginInit();
            picture.CacheOption = BitmapCacheOption.OnLoad;
            picture.StreamSource = file;
            picture.EndInit();
            picture.Freeze();
            return picture;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or FormatException or COMException)
        {
            return null;
        }
    }

    private static bool CopyPicture(BitmapSource picture)
    {
        try
        {
            Clipboard.SetImage(picture);
            return true;
        }
        catch (ExternalException)
        {
            // Another program holds the clipboard; the file is saved all the same.
            return false;
        }
    }

    /// <summary>Windows' own answer, because the user can move Downloads to another drive.</summary>
    private static string DownloadsFolder()
    {
        var id = new Guid("374DE290-123F-4565-9164-39C4925E467B");
        var result = SHGetKnownFolderPath(ref id, 0, IntPtr.Zero, out var pointer);
        try
        {
            if (result == 0 && Marshal.PtrToStringUni(pointer) is { Length: > 0 } folder)
            {
                return folder;
            }
        }
        finally
        {
            Marshal.FreeCoTaskMem(pointer);
        }

        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
    }

    [DllImport("shell32.dll")]
    private static extern int SHGetKnownFolderPath(ref Guid id, uint flags, IntPtr token, out IntPtr path);
}
