using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using VideoPlayer.Core.Playback;
using VideoPlayer.Core.Summary;

namespace VideoPlayer.Core.Library;

/// <summary>
/// Small pictures for the playlist's thumbnail view, kept as JPEG files under the data folder.
/// A local video gets one frame from ffmpeg; a YouTube video gets its public thumbnail. A picture that is already
/// on disk is reused until the file changes, so a list opens without work after the first time.
/// </summary>
public sealed class ThumbnailStore(
    string directory,
    IFrameExtractor? frames,
    Func<string, CancellationToken, Task<byte[]?>> download)
{
    /// <summary>Seconds into the video where the frame is taken; a clip shorter than this falls back to its first frame.</summary>
    public const double FrameSeconds = 3;

    private readonly SemaphoreSlim _gate = new(2);

    public static string YouTubeThumbnailUrl(string videoId) => $"https://i.ytimg.com/vi/{videoId}/mqdefault.jpg";

    /// <summary>The cache file name: the same source, size and time always give the same name, and any change gives a new one.</summary>
    public static string CacheName(string source, long size, DateTime modifiedUtc)
    {
        var key = $"{source.ToUpperInvariant()}|{size}|{modifiedUtc.Ticks}";
        return Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes(key))).ToLowerInvariant() + ".jpg";
    }

    /// <summary>The picture's file path, or null when none could be made (no ffmpeg, no network, unreadable file).</summary>
    public async Task<string?> GetAsync(string source, CancellationToken cancel)
    {
        var videoId = YouTubeUrl.TryGetVideoId(source);
        string name;
        if (videoId is not null)
        {
            name = CacheName("youtube:" + videoId, 0, DateTime.MinValue);
        }
        else if (File.Exists(source))
        {
            var info = new FileInfo(source);
            name = CacheName(info.FullName, info.Length, info.LastWriteTimeUtc);
        }
        else
        {
            return null;
        }

        var target = Path.Combine(directory, name);
        if (File.Exists(target))
        {
            return target;
        }

        await _gate.WaitAsync(cancel).ConfigureAwait(false);
        try
        {
            if (File.Exists(target))
            {
                return target;
            }

            byte[]? bytes;
            if (videoId is not null)
            {
                bytes = await download(YouTubeThumbnailUrl(videoId), cancel).ConfigureAwait(false);
            }
            else
            {
                bytes = frames is null ? null : await frames.ExtractAsync(source, FrameSeconds, cancel).ConfigureAwait(false)
                    ?? (frames is null ? null : await frames.ExtractAsync(source, 0, cancel).ConfigureAwait(false));
            }

            if (bytes is null || bytes.Length == 0)
            {
                return null;
            }

            Directory.CreateDirectory(directory);
            var partial = target + ".part";
            await File.WriteAllBytesAsync(partial, bytes, cancel).ConfigureAwait(false);
            File.Move(partial, target, overwrite: true);
            return target;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or HttpRequestException)
        {
            return null;
        }
        finally
        {
            _gate.Release();
        }
    }
}
