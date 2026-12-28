using VideoPlayer.Core.Safety;
using VideoPlayer.Core.Shell;

namespace VideoPlayer.Core.Playback;

/// <summary>
/// File &gt; 다른 이름으로 저장. OS save dialog only. Plain GET of the current http(s) URL.
/// No cookies, custom headers, Range, auth, or HLS key unwrapping.
/// </summary>
public static class UrlSaveAs
{
    public const bool UsesOsDialog = true;
    public const bool HasInAppSheet = false;
    public const bool PromptsForCookies = false;
    public const bool PromptsForKeys = false;
    public const bool PromptsForHeaders = false;

    public static bool CanSave(MediaSourceKind source, string? url)
        => source == MediaSourceKind.HttpUrl
           && OpenUrlRules.IsAcceptedHttpUrl(url)
           && !YouTubeUrl.IsYouTube(url);

    public static string SuggestedFileName(string url)
    {
        var name = OpenUrlRules.DisplayName(url);
        return string.IsNullOrWhiteSpace(name) || name == "(이름 없음)" ? "video.mp4" : name;
    }

    public static bool LooksLikeKeyedHls(ReadOnlySpan<byte> prefix)
    {
        var text = System.Text.Encoding.UTF8.GetString(prefix);
        if (!text.Contains("#EXTM3U", StringComparison.Ordinal))
        {
            return false;
        }

        return text.Contains("#EXT-X-KEY", StringComparison.OrdinalIgnoreCase)
               || text.Contains("#EXT-X-SESSION-KEY", StringComparison.OrdinalIgnoreCase);
    }

    public static ValidationResult ValidateDestination(string? path)
    {
        var check = PathValidator.ValidateLocalFilePath(path);
        if (!check.Success || check.FullPath is null)
        {
            return check;
        }

        var name = Path.GetFileName(check.FullPath);
        if (FileNameSanitizer.LooksMalicious(name))
        {
            return ValidationResult.Fail("저장 경로가 올바르지 않습니다.");
        }

        var directory = Path.GetDirectoryName(check.FullPath);
        if (string.IsNullOrEmpty(directory))
        {
            return ValidationResult.Fail("저장 경로가 올바르지 않습니다.");
        }

        return check;
    }
}

public sealed record UrlGetResult(
    bool Success,
    int? StatusCode,
    bool NeedsCredentials,
    string? Error,
    bool Cancelled = false);

/// <summary>Bytes written so far, and the full size when the server says it.</summary>
public readonly record struct UrlGetProgress(long Received, long? Total);

public interface IUrlGetClient
{
    Task<UrlGetResult> GetAsync(string url, string destinationPath, Action<UrlGetProgress>? onProgress, CancellationToken cancel);
}

/// <summary>
/// Bare GET. Cookie container off, no default credentials, no extra headers, no Range.
/// The bytes go to a temporary file beside the destination, which takes its place only when the whole file has arrived:
/// a failed or cancelled save leaves an existing file as it was.
/// </summary>
public sealed class PlainHttpGetClient(TimeSpan? stallLimit = null) : IUrlGetClient
{
    private static readonly TimeSpan ReportEvery = TimeSpan.FromMilliseconds(200);
    private readonly TimeSpan _stallLimit = stallLimit ?? TimeSpan.FromMinutes(1);

    public async Task<UrlGetResult> GetAsync(string url, string destinationPath, Action<UrlGetProgress>? onProgress, CancellationToken cancel)
    {
        var partial = $"{destinationPath}.{Guid.NewGuid():N}.part";
        try
        {
            using var handler = new HttpClientHandler
            {
                UseCookies = false,
                UseDefaultCredentials = false,
                PreAuthenticate = false,
                AllowAutoRedirect = true
            };
            using var client = new HttpClient(handler)
            {
                Timeout = TimeSpan.FromMinutes(2)
            };
            using var request = new HttpRequestMessage(HttpMethod.Get, url);

            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancel).ConfigureAwait(false);
            var code = (int)response.StatusCode;
            var wantsSecrets = code is 401 or 403 or 407
                               || response.Headers.WwwAuthenticate.Count > 0;
            if (wantsSecrets)
            {
                return new UrlGetResult(false, code, true, UiCopy.SaveAsNeedsSecrets);
            }

            if (!response.IsSuccessStatusCode)
            {
                return new UrlGetResult(false, code, false, UiCopy.NetworkFailed);
            }

            await CopyAsync(response, partial, onProgress, cancel).ConfigureAwait(false);

            if (FileLooksLikeKeyedHls(partial))
            {
                return new UrlGetResult(false, code, true, UiCopy.SaveAsNeedsSecrets);
            }

            cancel.ThrowIfCancellationRequested();
            await OnDisk(() =>
            {
                File.Move(partial, destinationPath, overwrite: true);
                return ValueTask.CompletedTask;
            }).ConfigureAwait(false);
            return new UrlGetResult(true, code, false, null);
        }
        catch (OperationCanceledException) when (cancel.IsCancellationRequested)
        {
            return new UrlGetResult(false, null, false, UiCopy.SaveAsCancelled, Cancelled: true);
        }
        catch (FileWriteException)
        {
            return new UrlGetResult(false, null, false, UiCopy.SaveAsCannotWrite);
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return new UrlGetResult(false, null, false, UiCopy.NetworkFailed);
        }
        finally
        {
            TryDelete(partial);
        }
    }

    /// <summary>A full disk or a folder without permission. A connection that breaks is an IOException too, and only the place where it happened tells them apart.</summary>
    private sealed class FileWriteException(Exception inner) : Exception(inner.Message, inner);

    private static async Task OnDisk(Func<ValueTask> write)
    {
        try
        {
            await write().ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new FileWriteException(ex);
        }
    }

    // HttpClient.Timeout ends with the headers, so a server that stops sending would otherwise hold the save forever.
    private async Task CopyAsync(HttpResponseMessage response, string path, Action<UrlGetProgress>? onProgress, CancellationToken cancel)
    {
        using var stall = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        var total = response.Content.Headers.ContentLength;
        await using var input = await response.Content.ReadAsStreamAsync(cancel).ConfigureAwait(false);
        FileStream? file = null;
        await OnDisk(() =>
        {
            // No buffer: what a full disk refuses is refused here, not again when the file closes.
            file = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None, bufferSize: 1);
            return ValueTask.CompletedTask;
        }).ConfigureAwait(false);
        await using var output = file!;
        var buffer = new byte[128 * 1024];
        var received = 0L;
        var reported = System.Diagnostics.Stopwatch.StartNew();
        while (true)
        {
            stall.CancelAfter(_stallLimit);
            var read = await input.ReadAsync(buffer, stall.Token).ConfigureAwait(false);
            if (read == 0)
            {
                return;
            }

            await OnDisk(() => output.WriteAsync(buffer.AsMemory(0, read), cancel)).ConfigureAwait(false);
            received += read;
            if (reported.Elapsed >= ReportEvery)
            {
                onProgress?.Invoke(new UrlGetProgress(received, total));
                reported.Restart();
            }
        }
    }

    private static bool FileLooksLikeKeyedHls(string path)
    {
        try
        {
            var info = new FileInfo(path);
            if (!info.Exists || info.Length == 0 || info.Length > 512 * 1024)
            {
                return false;
            }

            var prefix = File.ReadAllBytes(path);
            return UrlSaveAs.LooksLikeKeyedHls(prefix);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }
}

public sealed record UrlSaveResult(bool Success, string? Path, string Status, bool Cancelled = false);