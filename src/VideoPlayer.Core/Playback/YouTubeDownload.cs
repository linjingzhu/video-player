using System.Diagnostics;
using VideoPlayer.Core.Shell;

namespace VideoPlayer.Core.Playback;

/// <summary>
/// Saves the open YouTube video with yt-dlp. Cookie and credential options are never included.
/// </summary>
public sealed record YouTubeDownloadResult(bool Success, string Status);

public interface IYouTubeDownloadProcess
{
    int Run(string executable, IReadOnlyList<string> arguments);
}

public static class YouTubeDownload
{
    private const string MissingDestination = "저장 위치가 없습니다.";
    public const string NeedsRange = "재생 구간을 지정하세요.";

    public static bool CanDownload(string? pageUrl) => YouTubeUrl.IsYouTube(pageUrl);

    public static bool CanDownloadSection(string? pageUrl, double? startSeconds, double? endSeconds)
        => CanDownload(pageUrl) && IsSection(startSeconds, endSeconds);

    public static bool IsSection(double? startSeconds, double? endSeconds)
        => startSeconds is >= 0
           && endSeconds is not null
           && endSeconds.Value - startSeconds.Value >= 1;

    public static string SectionSpec(double startSeconds, double endSeconds)
        => "*" + Clock(startSeconds) + "-" + Clock(endSeconds);

    public static YouTubeDownloadResult Download(string pageUrl, string destinationPath, string? ytdlpPath)
        => Download(pageUrl, destinationPath, ytdlpPath, YtDlpProcess.Instance);

    public static YouTubeDownloadResult Download(
        string pageUrl,
        string destinationPath,
        string? ytdlpPath,
        IYouTubeDownloadProcess process)
    {
        if (!CanDownload(pageUrl))
        {
            return Fail(UiCopy.YouTubeLoadFailed);
        }

        if (string.IsNullOrWhiteSpace(ytdlpPath))
        {
            return Fail(UiCopy.YtDlpRequired);
        }

        if (string.IsNullOrWhiteSpace(destinationPath))
        {
            return Fail(MissingDestination);
        }

        return Run(ytdlpPath, process, ["-o", destinationPath, "--no-playlist", pageUrl]);
    }

    public static YouTubeDownloadResult DownloadSection(
        string pageUrl,
        string destinationPath,
        string? ytdlpPath,
        double startSeconds,
        double endSeconds)
        => DownloadSection(pageUrl, destinationPath, ytdlpPath, startSeconds, endSeconds, YtDlpProcess.Instance);

    public static YouTubeDownloadResult DownloadSection(
        string pageUrl,
        string destinationPath,
        string? ytdlpPath,
        double startSeconds,
        double endSeconds,
        IYouTubeDownloadProcess process)
    {
        if (!CanDownload(pageUrl))
        {
            return Fail(UiCopy.YouTubeLoadFailed);
        }

        if (!IsSection(startSeconds, endSeconds))
        {
            return Fail(NeedsRange);
        }

        if (string.IsNullOrWhiteSpace(ytdlpPath))
        {
            return Fail(UiCopy.YtDlpRequired);
        }

        if (string.IsNullOrWhiteSpace(destinationPath))
        {
            return Fail(MissingDestination);
        }

        return Run(
            ytdlpPath,
            process,
            [
                "-o", destinationPath,
                "--no-playlist",
                "--download-sections", SectionSpec(startSeconds, endSeconds),
                "--force-keyframes-at-cuts",
                pageUrl
            ]);
    }

    private static YouTubeDownloadResult Run(
        string ytdlpPath,
        IYouTubeDownloadProcess process,
        IReadOnlyList<string> arguments)
    {
        try
        {
            var exitCode = process.Run(ytdlpPath, arguments);
            return exitCode == 0
                ? new YouTubeDownloadResult(true, "")
                : Fail(UiCopy.YouTubeLoadFailed);
        }
        catch (Exception)
        {
            return Fail(UiCopy.YouTubeLoadFailed);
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

    /// <summary>
    /// Starts yt-dlp with an argument list and no shell. Does not set user, password, or domain.
    /// </summary>
    private sealed class YtDlpProcess : IYouTubeDownloadProcess
    {
        public static readonly YtDlpProcess Instance = new();

        public int Run(string executable, IReadOnlyList<string> arguments)
        {
            var start = new ProcessStartInfo
            {
                FileName = executable,
                UseShellExecute = false,
                CreateNoWindow = true,
                WorkingDirectory = WorkingDirectoryFor(arguments)
            };

            foreach (var argument in arguments)
            {
                start.ArgumentList.Add(argument);
            }

            using var process = Process.Start(start);
            if (process is null)
            {
                return -1;
            }

            process.WaitForExit();
            return process.ExitCode;
        }

        private static string WorkingDirectoryFor(IReadOnlyList<string> arguments)
        {
            var destination = OutputPath(arguments);
            if (!string.IsNullOrEmpty(destination))
            {
                var directory = Path.GetDirectoryName(destination);
                if (!string.IsNullOrEmpty(directory) && Directory.Exists(directory))
                {
                    return directory;
                }
            }

            return Environment.CurrentDirectory;
        }

        private static string? OutputPath(IReadOnlyList<string> arguments)
        {
            for (var index = 0; index < arguments.Count - 1; index++)
            {
                if (arguments[index] == "-o")
                {
                    return arguments[index + 1];
                }
            }

            return null;
        }
    }
}
