using System.ComponentModel;
using System.Diagnostics;

namespace VideoPlayer.Uninstall;

/// <summary>Finds and stops processes started from the install folder (Ieseo.exe, ffmpeg.exe, yt-dlp.exe), whose open files block deletion.</summary>
public static class ProcessCloser
{
    public static IReadOnlyList<Process> FindInside(string installDirectory)
    {
        var prefix = Path.TrimEndingDirectorySeparator(Path.GetFullPath(installDirectory)) + Path.DirectorySeparatorChar;
        var found = new List<Process>();
        foreach (var process in Process.GetProcesses())
        {
            string? path = null;
            try
            {
                if (process.Id != Environment.ProcessId)
                {
                    path = process.MainModule?.FileName;
                }
            }
            catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or NotSupportedException)
            {
            }

            if (path is not null && path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                found.Add(process);
            }
            else
            {
                process.Dispose();
            }
        }

        return found;
    }

    public static void Dispose(IReadOnlyList<Process> processes)
    {
        foreach (var process in processes)
        {
            process.Dispose();
        }
    }

    /// <summary>Asks each window to close first, so the player can save its resume point, then ends what is left.</summary>
    public static void Close(IReadOnlyList<Process> processes)
    {
        foreach (var process in processes)
        {
            try
            {
                if (!process.HasExited && process.MainWindowHandle != 0)
                {
                    process.CloseMainWindow();
                    process.WaitForExit(5000);
                }

                if (!process.HasExited)
                {
                    process.Kill();
                    process.WaitForExit(3000);
                }
            }
            catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or NotSupportedException)
            {
            }
            finally
            {
                process.Dispose();
            }
        }
    }
}
