using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using VideoPlayer.Core.Playback;

namespace VideoPlayer.Core.Transcripts;

public sealed record TranscriptExportResult(bool Success, string Status, string? Path = null, string? Source = null)
{
    public static TranscriptExportResult Fail(string status) => new(false, status);
}

/// <summary>
/// Saves one YouTube video's subtitles as a text file: reads the info with <c>-J --no-playlist</c>, picks the
/// track by <see cref="SubtitleTracks.Choices"/> and fetches it with <c>--write-subs</c> or
/// <c>--write-auto-subs</c>. Nothing here uses cookies, a login, headers or a range.
/// </summary>
public sealed class SubtitleExporter(IYtDlpRunner runner, string? ytdlpPath, string? tempRoot = null)
{
    public const string NoSubtitles = "이 영상에는 사용할 수 있는 자막이 없습니다.";
    public const string SubtitleFailed = "자막을 다운로드하지 못했습니다. 인터넷 연결을 확인하고 다시 시도하세요.";
    public const string FolderFailed = "저장 폴더를 만들거나 파일을 쓸 수 없습니다.";
    public const string NotVideo = "유튜브 영상 주소가 아닙니다.";

    public static IReadOnlyList<string> InfoArguments(string id)
        => ["--ignore-config", "-J", "--no-playlist", "--no-warnings", "--encoding", "utf-8", YouTubeUrl.WatchUrl(id)];

    public static IReadOnlyList<string> SubtitleArguments(string id, SubtitleChoice choice, string folder)
        =>
        [
            "--ignore-config",
            "--skip-download",
            "--no-playlist",
            "--no-warnings",
            choice.IsAuto ? "--write-auto-subs" : "--write-subs",
            "--sub-langs", Regex.Escape(choice.Lang),
            "--sub-format", "vtt/srt/best",
            "-P", folder,
            "-o", "%(id)s.%(ext)s",
            YouTubeUrl.WatchUrl(id)
        ];

    /// <exception cref="OperationCanceledException">Cancelled: the running yt-dlp was ended and nothing is left of this video.</exception>
    public TranscriptExportResult Export(string videoId, string outputFolder, CancellationToken cancel = default)
    {
        var fetched = FetchTranscript(videoId, cancel);
        if (!fetched.Success)
        {
            return TranscriptExportResult.Fail(fetched.Status);
        }

        var content = TranscriptDocument.Render(fetched.SourceLabel!, fetched.Lines, timestamps: false);
        cancel.ThrowIfCancellationRequested();
        return Write(outputFolder, videoId, fetched.Title, content, fetched.Kind!);
    }

    /// <summary>As <see cref="Export"/>, into a file the user named. Returns null when it was saved, else why not.</summary>
    public string? SaveTo(string videoId, string path, CancellationToken cancel = default)
    {
        var fetched = FetchTranscript(videoId, cancel);
        if (!fetched.Success)
        {
            return fetched.Status;
        }

        var content = TranscriptDocument.Render(fetched.SourceLabel!, fetched.Lines, timestamps: false);
        cancel.ThrowIfCancellationRequested();
        try
        {
            File.WriteAllText(path, content, new UTF8Encoding(false));
            return null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return FolderFailed;
        }
    }

    /// <summary>The video's subtitles, picked by <see cref="SubtitleTracks.Choices"/>, as timed lines. Nothing is written.</summary>
    public TranscriptFetch FetchTranscript(string videoId, CancellationToken cancel = default)
    {
        if (YouTubeUrl.TryGetVideoId(YouTubeUrl.WatchUrl(videoId)) != videoId)
        {
            return TranscriptFetch.Fail(NotVideo);
        }

        if (string.IsNullOrWhiteSpace(ytdlpPath))
        {
            return TranscriptFetch.Fail(Shell.UiCopy.YtDlpRequired);
        }

        try
        {
            var info = runner.Run(ytdlpPath, InfoArguments(videoId), cancel);
            if (info.ExitCode != 0)
            {
                return TranscriptFetch.Fail(YtDlpErrors.Describe(info.StdErr));
            }

            using var document = JsonDocument.Parse(info.StdOut);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return TranscriptFetch.Fail(YtDlpErrors.Generic);
            }

            if (Reject(root) is { } rejected)
            {
                return TranscriptFetch.Fail(rejected);
            }

            var title = root.TryGetProperty("title", out var titleValue) && titleValue.ValueKind == JsonValueKind.String
                ? titleValue.GetString()
                : null;
            var choices = SubtitleTracks.Choices(root, null);
            if (choices.Count == 0)
            {
                return TranscriptFetch.Fail(NoSubtitles, noSubtitles: true, title: title);
            }

            foreach (var choice in choices)
            {
                var lines = Fetch(videoId, choice, cancel);
                if (lines.Count == 0)
                {
                    continue;
                }

                return new TranscriptFetch(
                    true,
                    "",
                    title,
                    lines,
                    choice.IsAuto ? TranscriptDocument.SourceAuto : TranscriptDocument.SourceManual,
                    choice.Kind,
                    false);
            }

            return TranscriptFetch.Fail(SubtitleFailed, noSubtitles: true, title: title);
        }
        catch (JsonException)
        {
            return TranscriptFetch.Fail(YtDlpErrors.Generic);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or FormatException or OverflowException or RegexMatchTimeoutException or System.ComponentModel.Win32Exception)
        {
            return TranscriptFetch.Fail(SubtitleFailed);
        }
    }

    private static string? Reject(JsonElement info)
    {
        if (info.TryGetProperty("_type", out var type) && type.GetString() == "playlist")
        {
            return NotVideo;
        }

        var availability = info.TryGetProperty("availability", out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
        return availability switch
        {
            "private" => YtDlpErrors.Private,
            "subscriber_only" => YtDlpErrors.MembersOnly,
            "premium_only" => YtDlpErrors.Paid,
            _ => null
        };
    }

    private IReadOnlyList<SubtitleLine> Fetch(string videoId, SubtitleChoice choice, CancellationToken cancel)
    {
        var folder = Path.Combine(tempRoot ?? Path.GetTempPath(), "ieseo-sub-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            var run = runner.Run(ytdlpPath!, SubtitleArguments(videoId, choice, folder), cancel);
            if (run.ExitCode != 0)
            {
                return [];
            }

            var files = Directory.GetFiles(folder)
                .Where(path => !path.EndsWith(".part", StringComparison.OrdinalIgnoreCase)
                    && Path.GetExtension(path).ToLowerInvariant() is ".vtt" or ".srt" or ".json3" or ".json")
                .OrderBy(path => Path.GetExtension(path).Equals(".vtt", StringComparison.OrdinalIgnoreCase) ? 0 : 1)
                .ThenBy(path => path, StringComparer.Ordinal);
            foreach (var file in files)
            {
                var raw = File.ReadAllText(file, Encoding.UTF8);
                if (string.IsNullOrWhiteSpace(raw) || !SubtitleText.LooksLikeSubtitle(raw))
                {
                    continue;
                }

                var lines = SubtitleText.ToLines(raw, Path.GetExtension(file).TrimStart('.'), dedupe: choice.IsAuto);
                if (lines.Count > 0)
                {
                    return lines;
                }
            }

            return [];
        }
        finally
        {
            DeleteFolder(folder);
        }
    }

    // A program that was just ended lets go of its files a moment later. The player that closes waits two seconds in all, so this gives up after one.
    private static void DeleteFolder(string folder)
    {
        for (var tries = 0; tries < 10 && Directory.Exists(folder); tries++)
        {
            try
            {
                Directory.Delete(folder, recursive: true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Thread.Sleep(100);
            }
        }
    }

    private static TranscriptExportResult Write(string outputFolder, string videoId, string? title, string content, string source)
    {
        try
        {
            Directory.CreateDirectory(outputFolder);
            var path = Path.Combine(outputFolder, TranscriptDocument.BuildFileName(videoId, title));
            File.WriteAllText(path, content, new UTF8Encoding(false));
            return new TranscriptExportResult(true, "", path, source);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return TranscriptExportResult.Fail(FolderFailed);
        }
    }
}

/// <summary>
/// Exports several videos with at most three yt-dlp jobs running at once. A cancelled batch ends them and is over only when their
/// temporary files are gone; the texts that were already saved stay.
/// </summary>
public static class SubtitleBatch
{
    public const int MaxAtOnce = 3;

    public static async Task<IReadOnlyList<(string Id, TranscriptExportResult Result)>> RunAsync(
        IReadOnlyList<string> ids,
        SubtitleExporter exporter,
        string outputFolder,
        Action<int, int>? progress = null,
        CancellationToken cancel = default)
    {
        using var gate = new SemaphoreSlim(MaxAtOnce);
        var done = 0;
        var tasks = ids.Select(async id =>
        {
            await gate.WaitAsync(cancel).ConfigureAwait(false);
            try
            {
                TranscriptExportResult result;
                try
                {
                    result = await Task.Run(() => exporter.Export(id, outputFolder, cancel), cancel).ConfigureAwait(false);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    result = TranscriptExportResult.Fail(SubtitleExporter.SubtitleFailed);
                }

                progress?.Invoke(Interlocked.Increment(ref done), ids.Count);
                return (id, result);
            }
            finally
            {
                gate.Release();
            }
        });
        return await Task.WhenAll(tasks).ConfigureAwait(false);
    }
}

/// <summary>Timed subtitle lines of one video, or the reason there are none. <c>NoSubtitles</c> means speech recognition is the way on.</summary>
public sealed record TranscriptFetch(
    bool Success,
    string Status,
    string? Title,
    IReadOnlyList<SubtitleLine> Lines,
    string? SourceLabel,
    string? Kind,
    bool NoSubtitles)
{
    public static TranscriptFetch Fail(string status, bool noSubtitles = false, string? title = null)
        => new(false, status, title, [], null, null, noSubtitles);
}
