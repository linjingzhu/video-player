using System.ComponentModel;
using System.Diagnostics;
using System.Text;

namespace VideoPlayer.Core.Summary;

public sealed record ToolResult(int ExitCode, string StdOut, string StdErr, bool Cancelled = false, bool TimedOut = false)
{
    public bool Success => ExitCode == 0 && !Cancelled && !TimedOut;
}

/// <summary>Runs a helper program (ffmpeg, yt-dlp, whisper) with arguments, never through a shell.</summary>
public interface IToolProcess
{
    Task<ToolResult> RunAsync(
        string executable,
        IReadOnlyList<string> arguments,
        CancellationToken cancel,
        Action<string>? onErrorLine = null,
        TimeSpan? timeout = null,
        Action<string>? onOutputLine = null);
}

public sealed class ToolProcess : IToolProcess
{
    public static ToolProcess Instance { get; } = new();

    public static readonly TimeSpan DefaultTimeout = TimeSpan.FromMinutes(30);

    public async Task<ToolResult> RunAsync(
        string executable,
        IReadOnlyList<string> arguments,
        CancellationToken cancel,
        Action<string>? onErrorLine = null,
        TimeSpan? timeout = null,
        Action<string>? onOutputLine = null)
    {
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
        start.Environment["PYTHONUTF8"] = "1";
        start.Environment["PYTHONIOENCODING"] = "utf-8";
        foreach (var argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        var error = new StringBuilder();
        var output = new StringBuilder();
        using var process = new Process { StartInfo = start };
        process.OutputDataReceived += (_, e) =>
        {
            if (e.Data is not null)
            {
                lock (output)
                {
                    if (output.Length < 64 * 1024)
                    {
                        output.AppendLine(e.Data);
                    }
                }

                onOutputLine?.Invoke(e.Data);
            }
        };
        process.ErrorDataReceived += (_, e) =>
        {
            if (e.Data is null)
            {
                return;
            }

            lock (error)
            {
                if (error.Length < 64 * 1024)
                {
                    error.AppendLine(e.Data);
                }
            }

            onErrorLine?.Invoke(e.Data);
        };

        try
        {
            if (!process.Start())
            {
                return new ToolResult(-1, "", "start failed");
            }
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or IOException)
        {
            return new ToolResult(-1, "", ex.Message);
        }

        BehindThePlayer(process);
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        limit.CancelAfter(timeout ?? DefaultTimeout);
        try
        {
            await process.WaitForExitAsync(limit.Token).ConfigureAwait(false);
            process.WaitForExit();
            return new ToolResult(process.ExitCode, output.ToString(), error.ToString());
        }
        catch (OperationCanceledException)
        {
            Kill(process);
            return cancel.IsCancellationRequested
                ? new ToolResult(-1, "", "", Cancelled: true)
                : new ToolResult(-1, "", "", TimedOut: true);
        }
    }

    /// <summary>Encoding and speech recognition take every core there is. The player goes first, so that the picture does not stutter meanwhile.</summary>
    public static void BehindThePlayer(Process process)
    {
        try
        {
            process.PriorityClass = ProcessPriorityClass.BelowNormal;
        }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception)
        {
            // It has ended already.
        }
    }

    /// <summary>Ends a program and everything it started: yt-dlp.exe only starts the program that does the work.</summary>
    internal static void Kill(Process process)
    {
        try
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception or AggregateException)
        {
        }
    }
}
