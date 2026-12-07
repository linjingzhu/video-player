namespace VideoPlayer.Tests;

internal static class RepoSources
{
    public static string Read(string relative) => File.ReadAllText(Find(relative));

    public static string MainWindowCode()
    {
        var dir = Path.GetDirectoryName(Find(Path.Combine("src", "VideoPlayer.App", "MainWindow.xaml.cs")))
            ?? throw new DirectoryNotFoundException("VideoPlayer.App");
        return string.Join(
            "\n",
            Directory.GetFiles(dir, "MainWindow*.cs").OrderBy(path => path, StringComparer.Ordinal).Select(File.ReadAllText));
    }

    public static string AppDirectory()
        => Path.GetDirectoryName(Find(Path.Combine("src", "VideoPlayer.App", "MainWindow.xaml")))
           ?? throw new DirectoryNotFoundException("VideoPlayer.App");

    public static string Find(string relative)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, relative);
            if (File.Exists(candidate))
            {
                return candidate;
            }

            dir = dir.Parent;
        }

        throw new FileNotFoundException(relative);
    }
}
