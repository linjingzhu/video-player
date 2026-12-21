using VideoPlayer.Core.Library;
using VideoPlayer.Core.Summary;

namespace VideoPlayer.Tests;

public class PlaylistThumbnailTests
{
    [Fact]
    public void The_thumbnail_view_is_off_by_default_and_is_kept_in_the_settings_file()
    {
        var settings = new AppSettings();
        Assert.False(settings.PlaylistThumbnails);

        settings.SetPlaylistThumbnails(true);
        var reloaded = AppSettings.FromJson(settings.ToJson());
        Assert.True(reloaded.PlaylistThumbnails);
        Assert.False(AppSettings.FromJson("{}").PlaylistThumbnails);
    }

    [Fact]
    public void The_cache_name_changes_when_the_file_changes_and_not_otherwise()
    {
        var when = new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc);
        var name = ThumbnailStore.CacheName(@"C:\v\a.mp4", 100, when);

        Assert.Equal(name, ThumbnailStore.CacheName(@"c:\v\A.MP4", 100, when));
        Assert.NotEqual(name, ThumbnailStore.CacheName(@"C:\v\a.mp4", 101, when));
        Assert.NotEqual(name, ThumbnailStore.CacheName(@"C:\v\a.mp4", 100, when.AddSeconds(1)));
        Assert.EndsWith(".jpg", name, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_local_video_gets_one_frame_that_is_reused_the_second_time()
    {
        using var temp = new TempDir();
        var video = Path.Combine(temp.Path, "a.mp4");
        await File.WriteAllBytesAsync(video, [1, 2, 3]);
        var frames = new FakeFrames([9, 9, 9]);
        var store = new ThumbnailStore(Path.Combine(temp.Path, "thumbs"), frames, (_, _) => Task.FromResult<byte[]?>(null));

        var first = await store.GetAsync(video, CancellationToken.None);
        var second = await store.GetAsync(video, CancellationToken.None);

        Assert.NotNull(first);
        Assert.Equal(first, second);
        Assert.Equal([9, 9, 9], await File.ReadAllBytesAsync(first!));
        Assert.Equal(1, frames.Calls);
        Assert.Equal(ThumbnailStore.FrameSeconds, frames.LastSeconds);
    }

    [Fact]
    public async Task A_clip_shorter_than_the_frame_time_falls_back_to_its_first_frame()
    {
        using var temp = new TempDir();
        var video = Path.Combine(temp.Path, "short.mp4");
        await File.WriteAllBytesAsync(video, [1]);
        var frames = new FakeFrames([7], failAbove: 0);
        var store = new ThumbnailStore(Path.Combine(temp.Path, "thumbs"), frames, (_, _) => Task.FromResult<byte[]?>(null));

        Assert.NotNull(await store.GetAsync(video, CancellationToken.None));
        Assert.Equal(2, frames.Calls);
        Assert.Equal(0, frames.LastSeconds);
    }

    [Fact]
    public async Task A_youtube_video_uses_its_public_thumbnail_and_a_missing_file_gives_none()
    {
        using var temp = new TempDir();
        string? asked = null;
        var store = new ThumbnailStore(Path.Combine(temp.Path, "thumbs"), null, (url, _) =>
        {
            asked = url;
            return Task.FromResult<byte[]?>([5, 5]);
        });

        var file = await store.GetAsync("https://www.youtube.com/watch?v=jNQXAC9IVRw", CancellationToken.None);

        Assert.NotNull(file);
        Assert.Equal("https://i.ytimg.com/vi/jNQXAC9IVRw/mqdefault.jpg", asked);
        Assert.Null(await store.GetAsync(Path.Combine(temp.Path, "missing.mp4"), CancellationToken.None));
    }

    [Fact]
    public void The_playlist_header_has_a_toggle_that_names_the_view_it_switches_to()
    {
        var xaml = RepoSources.Read("src/VideoPlayer.App/MainWindow.xaml");
        var code = RepoSources.Read("src/VideoPlayer.App/MainWindow.PlaylistThumbnails.cs");
        Assert.Contains("x:Name=\"PlaylistViewToggle\" Click=\"PlaylistView_Click\"", xaml, StringComparison.Ordinal);
        Assert.Contains("thumbs ? \"목록 보기\" : \"썸네일 보기\"", code, StringComparison.Ordinal);
        Assert.Contains("Material.ViewList", code, StringComparison.Ordinal);
        Assert.Contains("Material.ViewModule", xaml, StringComparison.Ordinal);
    }

    private sealed class FakeFrames(byte[] bytes, double? failAbove = null) : IFrameExtractor
    {
        public int Calls { get; private set; }

        public double LastSeconds { get; private set; }

        public Task<byte[]?> ExtractAsync(string input, double seconds, CancellationToken cancel)
        {
            Calls++;
            LastSeconds = seconds;
            return Task.FromResult<byte[]?>(failAbove is { } limit && seconds > limit ? null : bytes);
        }
    }

    private sealed class TempDir : IDisposable
    {
        public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "ieseo-thumb-" + Guid.NewGuid().ToString("N"));

        public TempDir() => Directory.CreateDirectory(Path);

        public void Dispose()
        {
            try
            {
                Directory.Delete(Path, true);
            }
            catch (IOException)
            {
            }
        }
    }
}
