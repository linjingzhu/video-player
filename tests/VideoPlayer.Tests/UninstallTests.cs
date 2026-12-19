using VideoPlayer.Core.Safety;
using VideoPlayer.Uninstall;

namespace VideoPlayer.Tests;

public sealed class UninstallTests : IDisposable
{
    private static readonly TimeSpan NoWait = TimeSpan.Zero;
    private readonly string _scratch = Path.Combine(Path.GetTempPath(), "ieseo-uninstall-test-" + Guid.NewGuid().ToString("N"));

    public UninstallTests() => Directory.CreateDirectory(_scratch);

    public void Dispose()
    {
        try
        {
            foreach (var file in Directory.EnumerateFiles(_scratch, "*", SearchOption.AllDirectories))
            {
                File.SetAttributes(file, FileAttributes.Normal);
            }

            Directory.Delete(_scratch, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    private string Install(string manifest, params string[] files)
    {
        var root = Path.Combine(_scratch, "app");
        Directory.CreateDirectory(root);
        foreach (var relative in files.Append(InstallManifest.UninstallerFileName))
        {
            var path = Path.Combine(root, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, "x");
        }

        File.WriteAllText(InstallManifest.ManifestPath(root), manifest);
        return root;
    }

    [Fact]
    public void Manifest_keeps_relative_entries_and_accepts_either_slash()
    {
        var root = Path.Combine(_scratch, "app");
        var entries = InstallManifest.Parse(root, new[] { "a.dll", "sub/b.dll", @"sub\c.dll", "", "# note", "a.dll" });

        Assert.Equal(
            new[] { Path.Combine(root, "a.dll"), Path.Combine(root, "sub", "b.dll"), Path.Combine(root, "sub", "c.dll") },
            entries.Files);
        Assert.Empty(entries.Rejected);
    }

    [Fact]
    public void Manifest_rejects_entries_that_leave_the_install_folder()
    {
        var root = Path.Combine(_scratch, "app");
        var outsider = Path.Combine(_scratch, "outside.txt");
        var entries = InstallManifest.Parse(root, new[] { @"..\outside.txt", "sub/../../outside.txt", outsider, @"\Windows\win.ini", "ok.dll" });

        Assert.Equal(new[] { Path.Combine(root, "ok.dll") }, entries.Files);
        Assert.Equal(4, entries.Rejected.Count);
    }

    [Fact]
    public void Manifest_does_not_list_the_uninstaller_or_itself_among_the_files()
    {
        var root = Path.Combine(_scratch, "app");
        var entries = InstallManifest.Parse(root, new[] { "UNINSTALL.EXE", InstallManifest.FileName, "a.dll" });

        Assert.Equal(new[] { Path.Combine(root, "a.dll") }, entries.Files);
    }

    [Fact]
    public void Remove_deletes_listed_files_and_the_folder_but_not_what_the_user_added()
    {
        var root = Install("Ieseo.exe\nsub/lib.dll\n", "Ieseo.exe", Path.Combine("sub", "lib.dll"), "mine.txt");

        var result = Uninstaller.RemoveInstall(root, NoWait);

        Assert.Empty(result.Failed);
        Assert.False(File.Exists(Path.Combine(root, "Ieseo.exe")));
        Assert.False(Directory.Exists(Path.Combine(root, "sub")));
        Assert.False(File.Exists(InstallManifest.UninstallerPath(root)));
        Assert.False(File.Exists(InstallManifest.ManifestPath(root)));
        Assert.True(File.Exists(Path.Combine(root, "mine.txt")));
        Assert.False(result.InstallFolderRemoved);
    }

    [Fact]
    public void Remove_takes_the_whole_folder_when_nothing_else_is_in_it()
    {
        var root = Install("Ieseo.exe\n", "Ieseo.exe");

        var result = Uninstaller.RemoveInstall(root, NoWait);

        Assert.Empty(result.Failed);
        Assert.True(result.InstallFolderRemoved);
        Assert.False(Directory.Exists(root));
    }

    [Fact]
    public void Remove_deletes_read_only_files()
    {
        var root = Install("Ieseo.exe\n", "Ieseo.exe");
        File.SetAttributes(Path.Combine(root, "Ieseo.exe"), FileAttributes.ReadOnly);

        Assert.Empty(Uninstaller.RemoveInstall(root, NoWait).Failed);
        Assert.False(File.Exists(Path.Combine(root, "Ieseo.exe")));
    }

    [Fact]
    public void Remove_never_touches_a_file_outside_the_install_folder()
    {
        var outsider = Path.Combine(_scratch, "outside.txt");
        File.WriteAllText(outsider, "keep");
        var root = Install("..\\outside.txt\nIeseo.exe\n", "Ieseo.exe");

        Uninstaller.RemoveInstall(root, NoWait);

        Assert.True(File.Exists(outsider));
    }

    [Fact]
    public void A_locked_file_is_reported_and_leaves_the_uninstaller_so_the_run_can_be_repeated()
    {
        var root = Install("Ieseo.exe\nlocked.dll\n", "Ieseo.exe", "locked.dll");
        var locked = Path.Combine(root, "locked.dll");

        UninstallResult result;
        using (new FileStream(locked, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            result = Uninstaller.RemoveInstall(root, NoWait, attempts: 2);
        }

        Assert.Equal(new[] { locked }, result.Failed);
        Assert.False(File.Exists(Path.Combine(root, "Ieseo.exe")));
        Assert.True(File.Exists(InstallManifest.UninstallerPath(root)));
        Assert.True(File.Exists(InstallManifest.ManifestPath(root)));

        Assert.Empty(Uninstaller.RemoveInstall(root, NoWait).Failed);
        Assert.False(File.Exists(locked));
    }

    [Fact]
    public void User_data_is_the_appdata_folder_and_ignores_the_data_directory_override()
    {
        var before = Environment.GetEnvironmentVariable(CrashLog.DataDirectoryVariable);
        try
        {
            Environment.SetEnvironmentVariable(CrashLog.DataDirectoryVariable, _scratch);
            var expected = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), CrashLog.FolderName);
            Assert.Equal(expected, Uninstaller.UserDataDirectory());
        }
        finally
        {
            Environment.SetEnvironmentVariable(CrashLog.DataDirectoryVariable, before);
        }
    }

    [Fact]
    public void Removing_user_data_deletes_the_folder_and_accepts_one_that_is_already_gone()
    {
        var data = Path.Combine(_scratch, "data");
        Directory.CreateDirectory(Path.Combine(data, "nested"));
        File.WriteAllText(Path.Combine(data, "resume.json"), "{}");

        Assert.True(Uninstaller.RemoveUserData(data, NoWait));
        Assert.False(Directory.Exists(data));
        Assert.True(Uninstaller.RemoveUserData(data, NoWait));
    }

    [Fact]
    public void Options_read_the_quiet_purge_and_relocated_switches()
    {
        Assert.Equal(new UninstallOptions(false, false, null), UninstallOptions.Parse(Array.Empty<string>()));
        Assert.Equal(new UninstallOptions(true, true, null), UninstallOptions.Parse(new[] { "/s", "--PURGE-DATA" }));
        Assert.Equal(new UninstallOptions(true, false, @"C:\Apps\Ieseo"), UninstallOptions.Parse(new[] { "--quiet", "--relocated", @"C:\Apps\Ieseo" }));
        Assert.Null(UninstallOptions.Parse(new[] { "--relocated" }).RelocatedInstallDirectory);
    }
}
