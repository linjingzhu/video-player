using System.Globalization;
using System.Text;

namespace VideoPlayer.Core.Safety;

/// <summary>
/// Append-only crash log under AppData. Logging must not throw: a full disk
/// or a locked file is not another crash.
/// </summary>
public static class CrashLog
{
    public const string FolderName = "VideoPlayer";
    public const string FileName = "crash.log";
    /// <summary>At this size the log becomes <c>crash.old.log</c> and starts again: a fault that repeats on every tick must not fill the disk.</summary>
    public const long MaxBytes = 1024 * 1024;
    public const string OldFileName = "crash.old.log";
    public const string BannerText = "문제가 생겼지만 계속 쓸 수 있습니다. 이상하면 앱을 껐다 켜 주세요.";

    /// <summary>Names a folder that replaces the AppData one, so a test run never reads or writes the user's saved state.</summary>
    public const string DataDirectoryVariable = "IESEO_DATA_DIR";

    public static string DefaultDirectory()
        => Environment.GetEnvironmentVariable(DataDirectoryVariable) is { Length: > 0 } overridden
            ? overridden
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), FolderName);

    public static string FormatEntry(DateTimeOffset when, string source, Exception? exception, bool terminating = false)
    {
        var header = new StringBuilder();
        header.Append(when.ToString("yyyy-MM-dd HH:mm:ss.fffK", CultureInfo.InvariantCulture));
        header.Append(" [");
        header.Append(string.IsNullOrWhiteSpace(source) ? "unknown" : source.Trim());
        header.Append(']');
        if (terminating)
        {
            header.Append(" terminating");
        }

        if (exception is null)
        {
            header.Append(" (no exception)");
            header.AppendLine();
            return header.ToString();
        }

        header.Append(' ');
        header.Append(exception.GetType().FullName);
        header.Append(": ");
        header.AppendLine(exception.Message);
        header.AppendLine(exception.ToString());
        return header.ToString();
    }

    public static bool TryAppend(string directory, string entry)
    {
        if (string.IsNullOrWhiteSpace(directory) || string.IsNullOrEmpty(entry))
        {
            return false;
        }

        try
        {
            Directory.CreateDirectory(directory);
            var path = Path.Combine(directory, FileName);
            if (new FileInfo(path) is { Exists: true, Length: >= MaxBytes })
            {
                File.Move(path, Path.Combine(directory, OldFileName), overwrite: true);
            }

            File.AppendAllText(path, entry);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return false;
        }
    }
}
