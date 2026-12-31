using System.Diagnostics;
using System.Text;
using VideoPlayer.Core.Summary;

namespace VideoPlayer.Core.Transcripts;

public sealed record YtDlpRun(int ExitCode, string StdOut, string StdErr);

/// <summary>Runs yt-dlp and returns its exit code, standard output and standard error.</summary>
public interface IYtDlpRunner
{
    /// <exception cref="OperationCanceledException">Cancelled; the program was ended.</exception>
    YtDlpRun Run(string executable, IReadOnlyList<string> arguments, CancellationToken cancel);
}

/// <summary>The real process. No cookie, login, header or range option is ever added here.</summary>
public sealed class YtDlpProcessRunner : IYtDlpRunner
{
    public static YtDlpProcessRunner Instance { get; } = new();

    public const string TimeoutMarker = "ieseo:timeout";

    public int TimeoutMilliseconds { get; init; } = 120_000;

    public YtDlpRun Run(string executable, IReadOnlyList<string> arguments, CancellationToken cancel)
    {
        cancel.ThrowIfCancellationRequested();
        var start = new ProcessStartInfo
        {
            FileName = executable,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };
        // Korean titles must survive the pipe.
        start.Environment["PYTHONUTF8"] = "1";
        start.Environment["PYTHONIOENCODING"] = "utf-8";
        foreach (var argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        using var process = Process.Start(start);
        if (process is null)
        {
            return new YtDlpRun(-1, "", "");
        }

        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        limit.CancelAfter(TimeoutMilliseconds);
        try
        {
            process.WaitForExitAsync(limit.Token).GetAwaiter().GetResult();
        }
        catch (OperationCanceledException)
        {
            // Here and not in a callback of the token: that would run on the thread that cancels, and that is the window's.
            ToolProcess.Kill(process);
            // Kill returns before the programs are gone, and on a busy PC they hold their files for more than a second longer.
            // They share these pipes, so the pipes close when the last of them has ended; the temporary folder can be deleted then.
            Task.WhenAll(stdout, stderr).Wait(TimeSpan.FromSeconds(5));
            cancel.ThrowIfCancellationRequested();
            return new YtDlpRun(-1, "", TimeoutMarker);
        }

        return new YtDlpRun(process.ExitCode, stdout.GetAwaiter().GetResult(), stderr.GetAwaiter().GetResult());
    }
}

/// <summary>Short Korean reasons for yt-dlp failures, ported from yt2txt's korean_ytdlp_error.</summary>
public static class YtDlpErrors
{
    public const string Private = "비공개 영상입니다.";
    public const string MembersOnly = "멤버십 전용 영상은 지원하지 않습니다.";
    public const string Paid = "유료 영상은 지원하지 않습니다.";
    public const string AgeRestricted = "연령 제한 영상은 지원하지 않습니다.";
    public const string BotCheck = "유튜브가 자동 접속으로 보고 막았습니다. 잠시 뒤 다시 시도하세요.";
    public const string Region = "이 지역에서는 볼 수 없는 영상입니다.";
    public const string Unavailable = "영상을 찾을 수 없거나 주소가 잘못되었습니다.";
    public const string Removed = "삭제된 영상입니다.";
    public const string Generic = "영상 정보를 가져오지 못했습니다.";
    public const string TimedOut = "시간이 너무 오래 걸려 중단했습니다.";

    /// <summary>"Sign in to confirm you're not a bot": the address was limited for a while, the video itself is open to everyone.</summary>
    public static bool IsBotCheck(string? stderr)
        => stderr?.Contains("not a bot", StringComparison.OrdinalIgnoreCase) == true;

    public static string Describe(string? stderr)
    {
        var text = (stderr ?? "").ToLowerInvariant();
        if (text.Contains(YtDlpProcessRunner.TimeoutMarker))
        {
            return TimedOut;
        }

        if (text.Contains("private video") || text.Contains("video is private"))
        {
            return Private;
        }

        if (text.Contains("members-only") || text.Contains("members only")
            || text.Contains("join this channel") || text.Contains("channel members"))
        {
            return MembersOnly;
        }

        if (IsBotCheck(text))
        {
            return BotCheck;
        }

        if (text.Contains("confirm your age") || text.Contains("age-restricted")
            || text.Contains("age restricted") || text.Contains("sign in to confirm"))
        {
            return AgeRestricted;
        }

        if (text.Contains("available in your country") || text.Contains("geo restricted") || text.Contains("geo-restricted"))
        {
            return Region;
        }

        if (text.Contains("private"))
        {
            return Private;
        }

        if (text.Contains("removed"))
        {
            return Removed;
        }

        if (text.Contains("unavailable") || text.Contains("not available"))
        {
            return Unavailable;
        }

        return Generic;
    }
}
