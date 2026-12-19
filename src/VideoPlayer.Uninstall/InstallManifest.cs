namespace VideoPlayer.Uninstall;

public sealed record ManifestEntries(IReadOnlyList<string> Files, IReadOnlyList<string> Rejected);

/// <summary>
/// The list of files the release zip put in the install folder. Only listed
/// files are deleted, so a folder the user unzipped into Downloads or Desktop
/// keeps everything else that lives there.
/// </summary>
public static class InstallManifest
{
    public const string FileName = "uninstall-files.txt";
    public const string UninstallerFileName = "uninstall.exe";

    public static ManifestEntries Parse(string installDirectory, IEnumerable<string> lines)
    {
        var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(installDirectory));
        var prefix = root + Path.DirectorySeparatorChar;
        var files = new List<string>();
        var rejected = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var raw in lines)
        {
            var line = raw.Trim();
            if (line.Length == 0 || line[0] == '#')
            {
                continue;
            }

            var relative = line.Replace('/', Path.DirectorySeparatorChar);
            string full;
            try
            {
                if (Path.IsPathRooted(relative))
                {
                    rejected.Add(line);
                    continue;
                }

                full = Path.GetFullPath(Path.Combine(root, relative));
            }
            catch (ArgumentException)
            {
                rejected.Add(line);
                continue;
            }

            if (!full.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                rejected.Add(line);
                continue;
            }

            if (IsOwnFile(full, root))
            {
                continue;
            }

            if (seen.Add(full))
            {
                files.Add(full);
            }
        }

        return new ManifestEntries(files, rejected);
    }

    public static string UninstallerPath(string installDirectory) => Path.Combine(installDirectory, UninstallerFileName);

    public static string ManifestPath(string installDirectory) => Path.Combine(installDirectory, FileName);

    // These two go last, and only when everything else is gone, so a run that
    // could not delete a locked file can be repeated.
    private static bool IsOwnFile(string full, string root)
        => string.Equals(full, Path.Combine(root, UninstallerFileName), StringComparison.OrdinalIgnoreCase)
        || string.Equals(full, Path.Combine(root, FileName), StringComparison.OrdinalIgnoreCase);
}
