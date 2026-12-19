using System.Text;
using VideoPlayer.Core.Safety;

namespace VideoPlayer.Uninstall;

public sealed record UninstallResult(int Removed, IReadOnlyList<string> Failed, bool InstallFolderRemoved);

public static class Uninstaller
{
    public const int DefaultAttempts = 15;
    public static readonly TimeSpan DefaultRetryDelay = TimeSpan.FromMilliseconds(200);

    /// <summary>
    /// The folder the player writes resume points and settings to. The
    /// IESEO_DATA_DIR override is ignored on purpose: that variable can name any
    /// folder, and this one is deleted recursively.
    /// </summary>
    public static string UserDataDirectory()
        => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), CrashLog.FolderName);

    public static UninstallResult RemoveInstall(string installDirectory, TimeSpan retryDelay, int attempts = DefaultAttempts)
    {
        var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(installDirectory));
        var entries = InstallManifest.Parse(root, File.ReadAllLines(InstallManifest.ManifestPath(root), Encoding.UTF8));

        var removed = 0;
        var failed = new List<string>();
        foreach (var file in entries.Files)
        {
            var existed = File.Exists(file);
            if (!TryDeleteFile(file, retryDelay, attempts))
            {
                failed.Add(file);
            }
            else if (existed)
            {
                removed++;
            }
        }

        if (failed.Count == 0)
        {
            foreach (var own in new[] { InstallManifest.UninstallerPath(root), InstallManifest.ManifestPath(root) })
            {
                var existed = File.Exists(own);
                if (!TryDeleteFile(own, retryDelay, attempts))
                {
                    failed.Add(own);
                }
                else if (existed)
                {
                    removed++;
                }
            }
        }

        RemoveEmptyDirectories(root, entries.Files);
        return new UninstallResult(removed, failed, !Directory.Exists(root));
    }

    public static bool RemoveUserData(string dataDirectory, TimeSpan retryDelay, int attempts = DefaultAttempts)
    {
        for (var attempt = 1; attempt <= attempts; attempt++)
        {
            try
            {
                if (Directory.Exists(dataDirectory))
                {
                    Directory.Delete(dataDirectory, recursive: true);
                }

                return true;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                if (attempt == attempts)
                {
                    return false;
                }

                Thread.Sleep(retryDelay);
            }
        }

        return false;
    }

    private static bool TryDeleteFile(string path, TimeSpan retryDelay, int attempts)
    {
        for (var attempt = 1; attempt <= attempts; attempt++)
        {
            try
            {
                if (!File.Exists(path))
                {
                    return true;
                }

                File.SetAttributes(path, FileAttributes.Normal);
                File.Delete(path);
                return true;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                if (attempt == attempts)
                {
                    return false;
                }

                Thread.Sleep(retryDelay);
            }
        }

        return false;
    }

    // Never recursive: a directory that still holds a file the user added stays.
    private static void RemoveEmptyDirectories(string root, IEnumerable<string> files)
    {
        var directories = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { root };
        foreach (var file in files)
        {
            for (var dir = Path.GetDirectoryName(file); dir is not null && dir.Length > root.Length; dir = Path.GetDirectoryName(dir))
            {
                directories.Add(dir);
            }
        }

        foreach (var dir in directories.OrderByDescending(d => d.Length))
        {
            try
            {
                if (Directory.Exists(dir) && !Directory.EnumerateFileSystemEntries(dir).Any())
                {
                    Directory.Delete(dir, recursive: false);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
            }
        }
    }
}
