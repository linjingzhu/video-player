using System.Diagnostics;
using System.IO;
using VideoPlayer.Core.Clip;
using VideoPlayer.Core.Summary;
using Path = System.IO.Path;

namespace VideoPlayer.App.Clip;

public sealed class FfmpegClipRunner : IClipProcessRunner
{
    public FfmpegClipRunner(string? executable = null)
    {
        Executable = executable ?? Find();
    }

    /// <summary>Re-encoding a film takes longer than ten minutes, and cutting it off threw the finished part away.</summary>
    private static readonly TimeSpan Timeout = TimeSpan.FromHours(6);

    private readonly CancellationTokenSource _stop = new();

    public string? Executable { get; }

    /// <summary>Esc, or the window is closing: ends ffmpeg now and refuses another run, so each save gets its own runner. Left alone it went on for hours without its window.</summary>
    public void Stop() => _stop.Cancel();

    public ClipProcessResult Run(string executable, IReadOnlyList<string> arguments)
    {
        try
        {
            var start = new ProcessStartInfo
            {
                FileName = executable,
                RedirectStandardError = true,
                RedirectStandardOutput = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            foreach (var argument in arguments)
            {
                start.ArgumentList.Add(argument);
            }

            if (_stop.IsCancellationRequested)
            {
                return new ClipProcessResult(false, -1, "stopped");
            }

            using var process = Process.Start(start);
            if (process is null)
            {
                return new ClipProcessResult(false, -1, "ffmpeg");
            }

            ToolProcess.BehindThePlayer(process);
            // Both pipes are drained while ffmpeg runs. Reading them only after exit lets a re-encode or an animated
            // image fill the pipe, stop ffmpeg on its next write and hold the caller until the timeout.
            var errorTask = process.StandardError.ReadToEndAsync();
            var outputTask = process.StandardOutput.ReadToEndAsync();
            using var stopped = _stop.Token.Register(() => Kill(process));
            if (!process.WaitForExit(Timeout))
            {
                Kill(process);
                return new ClipProcessResult(false, -1, "ffmpeg timed out");
            }

            process.WaitForExit();
            outputTask.GetAwaiter().GetResult();
            var error = errorTask.GetAwaiter().GetResult();
            return new ClipProcessResult(process.ExitCode == 0, process.ExitCode, error);
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            return new ClipProcessResult(false, -1, ex.Message);
        }
    }

    private static void Kill(Process process)
    {
        try
        {
            process.Kill(entireProcessTree: true);
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
        }
    }

    public static string? Find(string? baseDirectory = null, string? pathEnv = null)
    {
        var root = baseDirectory ?? AppContext.BaseDirectory;
        foreach (var name in new[] { "ffmpeg.exe", "ffmpeg" })
        {
            var local = Path.Combine(root, name);
            if (File.Exists(local))
            {
                return local;
            }
        }

        var path = pathEnv ?? Environment.GetEnvironmentVariable("PATH");
        if (string.IsNullOrWhiteSpace(path))
        {
            return null;
        }

        foreach (var directory in path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            foreach (var name in new[] { "ffmpeg.exe", "ffmpeg" })
            {
                var candidate = Path.Combine(directory, name);
                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }
        }

        return null;
    }
}
