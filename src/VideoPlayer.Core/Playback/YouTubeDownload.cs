using System.Text.RegularExpressions;
using VideoPlayer.Core.Clip;
using VideoPlayer.Core.Shell;
using VideoPlayer.Core.Summary;

namespace VideoPlayer.Core.Playback;

/// <summary>
/// Saves the open YouTube video with yt-dlp. Cookie and credential options are never included.
/// </summary>
/// <param name="Success">The file is saved at <paramref name="Path"/>.</param>
/// <param name="Status">Why it failed (empty on success).</param>
/// <param name="Path">The saved file, which may carry another extension than the one typed (yt-dlp names it after the container it merged).</param>
/// <param name="Notice">A saved file that still needs a word of warning, for example one with no sound track.</param>
/// <param name="Cancelled">The person cancelled; nothing is left behind.</param>
public sealed record YouTubeDownloadResult(bool Success, string Status, string? Path = null, string? Notice = null, bool Cancelled = false);

/// <summary>What to save and where. A start and end (seconds) save only that section.</summary>
public sealed record YouTubeDownloadRequest(
    string PageUrl,
    string DestinationPath,
    string? YtDlpPath,
    string? FfmpegPath = null,
    double? StartSeconds = null,
    double? EndSeconds = null,
    Action<double>? OnProgress = null);

public static partial class YouTubeDownload
{
    private const string MissingDestination = "저장 위치가 없습니다.";
    public const string NeedsRange = "재생 구간을 지정하세요.";
    public const string Failed = "다운로드에 실패했습니다. 인터넷 연결과 남은 공간을 확인하고 다시 시도하세요.";
    public const string Refused = "유튜브가 다운로드를 거부했습니다. 앱 폴더에 deno.exe가 있는지 확인하고 잠시 뒤 다시 시도하세요.";
    public const string NoFileProduced = "다운로드한 파일을 찾지 못했습니다. 다른 폴더를 골라 다시 시도하세요.";
    public const string NoAudioNotice = "저장했지만 소리 트랙이 없습니다.";
    public const string CancelledStatus = "다운로드를 취소했습니다.";
    private const string Running = "유튜브 영상을 다운로드하는 중 · 취소는 Esc";
    private const string SectionRunning = "구간을 다운로드하는 중 · 끝날 때까지 진행률이 나오지 않습니다 · 취소는 Esc";

    /// <summary>Containers the save dialog offers; the person's choice also sets the container yt-dlp merges into.</summary>
    private static readonly string[] Containers = ["mp4", "mkv", "webm"];

    public static readonly TimeSpan Timeout = TimeSpan.FromHours(2);

    /// <summary>One line per update on stdout, easy to read back: "download:[ieseo] 42.5%".</summary>
    public const string ProgressTemplate = "download:[ieseo] %(progress._percent_str)s";

    /// <summary>The percent (0-100) in a progress line, or null for any other line.</summary>
    public static double? ParseProgress(string? line)
    {
        if (line is null)
        {
            return null;
        }

        var match = ProgressLinePattern().Match(line);
        return match.Success && double.TryParse(match.Groups[1].Value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var percent)
            ? Math.Clamp(percent, 0, 100)
            : null;
    }

    [GeneratedRegex(@"\[ieseo\]\s*([0-9]+(?:\.[0-9]+)?)%")]
    private static partial Regex ProgressLinePattern();

    /// <summary>What the notice says while it runs. No percent means a section: ffmpeg cuts it, and yt-dlp has nothing to report until it is done.</summary>
    public static string ProgressText(double? percent) => percent is { } known ? $"{Running} · {known:0}%" : SectionRunning;

    public static bool CanDownload(string? pageUrl) => YouTubeUrl.IsYouTube(pageUrl);

    public static bool CanDownloadSection(string? pageUrl, double? startSeconds, double? endSeconds)
        => CanDownload(pageUrl) && IsSection(startSeconds, endSeconds);

    public static bool IsSection(double? startSeconds, double? endSeconds)
        => startSeconds is >= 0
           && endSeconds is not null
           && endSeconds.Value - startSeconds.Value >= 1;

    public static string SectionSpec(double startSeconds, double endSeconds)
        => "*" + Clock(startSeconds) + "-" + Clock(endSeconds);

    /// <summary>The path without the container extension that was typed. yt-dlp adds the real extension itself.</summary>
    public static string Stem(string destinationPath)
    {
        var extension = Extension(destinationPath);
        return extension is null ? destinationPath : destinationPath[..^(extension.Length + 1)];
    }

    /// <summary>The container the person chose (mp4, mkv or webm), or null for any other or no extension.</summary>
    public static string? Extension(string destinationPath)
    {
        var typed = Path.GetExtension(destinationPath).TrimStart('.').ToLowerInvariant();
        return Containers.Contains(typed) ? typed : null;
    }

    /// <summary>
    /// The yt-dlp arguments. The output template ends in %(ext)s, so the file is named exactly as typed (a literal ".mp4" in the template
    /// made yt-dlp save "name.mp4.webm"), and the format asks for video plus audio explicitly. For mp4 the sort prefers H.264 and AAC,
    /// which every player opens; mkv and webm take the best streams.
    /// </summary>
    public static IReadOnlyList<string> BuildArguments(YouTubeDownloadRequest request)
    {
        var extension = Extension(request.DestinationPath);
        var arguments = new List<string> { "--ignore-config", "-f", "bv*+ba/b", "--no-playlist", "--force-overwrites", "--newline", "--progress-template", ProgressTemplate };
        if (extension is not null)
        {
            arguments.Add("--merge-output-format");
            arguments.Add(extension);
        }

        if (extension == "mp4")
        {
            arguments.Add("-S");
            arguments.Add("vcodec:h264,res,acodec:m4a");
        }

        if (!string.IsNullOrWhiteSpace(request.FfmpegPath))
        {
            arguments.Add("--ffmpeg-location");
            arguments.Add(request.FfmpegPath);
        }

        if (request.StartSeconds is { } start && request.EndSeconds is { } end)
        {
            arguments.Add("--download-sections");
            arguments.Add(SectionSpec(start, end));
            arguments.Add("--force-keyframes-at-cuts");
        }

        arguments.Add("-o");
        arguments.Add(Stem(request.DestinationPath).Replace("%", "%%", StringComparison.Ordinal) + ".%(ext)s");
        arguments.Add(request.PageUrl);
        return arguments;
    }

    public static async Task<YouTubeDownloadResult> DownloadAsync(
        YouTubeDownloadRequest request,
        IToolProcess process,
        CancellationToken cancel)
    {
        if (!CanDownload(request.PageUrl))
        {
            return Fail(UiCopy.YouTubeLoadFailed);
        }

        var section = request.StartSeconds is not null || request.EndSeconds is not null;
        if (section && !IsSection(request.StartSeconds, request.EndSeconds))
        {
            return Fail(NeedsRange);
        }

        if (string.IsNullOrWhiteSpace(request.YtDlpPath))
        {
            return Fail(UiCopy.YtDlpRequired);
        }

        var directory = string.IsNullOrWhiteSpace(request.DestinationPath) ? null : Path.GetDirectoryName(request.DestinationPath);
        if (string.IsNullOrEmpty(directory))
        {
            return Fail(MissingDestination);
        }

        // yt-dlp works in a folder of its own: --force-overwrites deletes the target before it downloads, and a cancelled or failed run must leave the old file.
        var work = Path.Combine(directory, ".ieseo-" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            Directory.CreateDirectory(work);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return Fail(Failed);
        }

        try
        {
            return await DownloadIntoAsync(request, work, process, cancel).ConfigureAwait(false);
        }
        finally
        {
            DeleteWorkFolder(work);
        }
    }

    private static async Task<YouTubeDownloadResult> DownloadIntoAsync(
        YouTubeDownloadRequest request,
        string work,
        IToolProcess process,
        CancellationToken cancel)
    {
        var staged = request with { DestinationPath = Path.Combine(work, Path.GetFileName(request.DestinationPath)) };
        var stem = Stem(staged.DestinationPath);
        ToolResult result;
        try
        {
            result = await process.RunAsync(request.YtDlpPath!, BuildArguments(staged), cancel, timeout: Timeout, onOutputLine: line =>
            {
                if (request.OnProgress is { } report && ParseProgress(line) is { } percent)
                {
                    report(percent);
                }
            }).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return new YouTubeDownloadResult(false, CancelledStatus, Cancelled: true);
        }
        catch (Exception)
        {
            return Fail(Failed);
        }

        if (result.Cancelled || cancel.IsCancellationRequested)
        {
            return new YouTubeDownloadResult(false, CancelledStatus, Cancelled: true);
        }

        if (!result.Success)
        {
            return Fail(Describe(result));
        }

        var saved = FindSavedFile(stem);
        if (saved is null)
        {
            return Fail(NoFileProduced);
        }

        string? notice = null;
        if (!string.IsNullOrWhiteSpace(request.FfmpegPath) && !await HasAudioAsync(process, request.FfmpegPath, saved, cancel).ConfigureAwait(false))
        {
            notice = NoAudioNotice;
        }

        var final = MoveIntoPlace(saved, Path.GetDirectoryName(request.DestinationPath)!);
        return final is null ? Fail(Failed) : new YouTubeDownloadResult(true, "", final, notice);
    }

    /// <summary>Puts the finished file beside the target. When the old one cannot be replaced (it is in use), the new one gets a free name.</summary>
    private static string? MoveIntoPlace(string saved, string directory)
    {
        var target = Path.Combine(directory, Path.GetFileName(saved));
        try
        {
            try
            {
                File.Move(saved, target, overwrite: true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                target = ClipSave.UniquePath(target);
                File.Move(saved, target);
            }

            return target;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    // A failed run leaves the video stream on its own ("name.f616.mp4"): a file with a picture and no sound, easily taken for the result.
    private static void DeleteWorkFolder(string work)
    {
        try
        {
            Directory.Delete(work, recursive: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // A piece still in use stays in its own folder.
        }
    }

    /// <summary>Why yt-dlp failed, from what it printed. Without a JavaScript runtime YouTube refuses the streams (HTTP 403).</summary>
    public static string Describe(ToolResult result)
    {
        var text = result.StdErr;
        if (text.Contains("HTTP Error 403", StringComparison.OrdinalIgnoreCase)
            || text.Contains("No supported JavaScript runtime", StringComparison.OrdinalIgnoreCase))
        {
            return Refused;
        }

        return Transcripts.YtDlpErrors.IsBotCheck(text) ? Transcripts.YtDlpErrors.BotCheck : Failed;
    }

    private static async Task<bool> HasAudioAsync(IToolProcess process, string ffmpegPath, string file, CancellationToken cancel)
    {
        try
        {
            // "ffmpeg -i file" with no output prints the streams and exits non-zero; the answer is in the text, not the exit code.
            var probe = await process.RunAsync(ffmpegPath, ["-hide_banner", "-i", file], cancel, timeout: TimeSpan.FromSeconds(30)).ConfigureAwait(false);
            return probe.StdErr.Contains("Audio:", StringComparison.Ordinal) || probe.StdOut.Contains("Audio:", StringComparison.Ordinal);
        }
        catch (Exception)
        {
            // Not being able to look is not a reason to warn.
            return true;
        }
    }

    // The pieces yt-dlp writes before it merges: "name.f616.mp4", "name.f251.webm", "name.mp4.part", "name.temp.mp4", "name.ytdl".
    [GeneratedRegex(@"\.(f(\d|hls|dash)[A-Za-z0-9_-]*\.[A-Za-z0-9]+(\.part)?|[A-Za-z0-9]+\.part|part|ytdl|temp\.[A-Za-z0-9]+)$", RegexOptions.IgnoreCase)]
    private static partial Regex PartialFilePattern();

    public static bool IsPartialFile(string fileName) => PartialFilePattern().IsMatch(fileName);

    /// <summary>The finished file: the newest "stem.*" that is not a leftover piece.</summary>
    public static string? FindSavedFile(string stem)
    {
        var directory = Path.GetDirectoryName(stem);
        var name = Path.GetFileName(stem);
        if (string.IsNullOrEmpty(directory) || !Directory.Exists(directory))
        {
            return null;
        }

        return Directory.EnumerateFiles(directory, name + ".*")
            .Where(file => !IsPartialFile(Path.GetFileName(file)))
            .OrderByDescending(File.GetLastWriteTimeUtc)
            .FirstOrDefault();
    }

    /// <summary>Deletes what a failed or cancelled run left beside the target. Never touches a finished file.</summary>
    public static void CleanPartialFiles(string stem)
    {
        var directory = Path.GetDirectoryName(stem);
        var name = Path.GetFileName(stem);
        if (string.IsNullOrEmpty(directory) || !Directory.Exists(directory))
        {
            return;
        }

        try
        {
            foreach (var file in Directory.EnumerateFiles(directory, name + ".*").Where(file => IsPartialFile(Path.GetFileName(file))).ToList())
            {
                try
                {
                    File.Delete(file);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    // A piece still in use is left; the next run overwrites it.
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }

    private static string Clock(double seconds)
    {
        if (double.IsNaN(seconds) || double.IsInfinity(seconds) || seconds < 0)
        {
            seconds = 0;
        }

        var totalMs = (long)Math.Round(seconds * 1000, MidpointRounding.AwayFromZero);
        var ms = (int)(totalMs % 1000);
        var totalSeconds = totalMs / 1000;
        var secs = (int)(totalSeconds % 60);
        var minutes = (int)((totalSeconds / 60) % 60);
        var hours = totalSeconds / 3600;
        return $"{hours}:{minutes:00}:{secs:00}.{ms:000}";
    }

    private static YouTubeDownloadResult Fail(string status) => new(false, status);
}
