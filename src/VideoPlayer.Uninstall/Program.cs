using System.Diagnostics;

namespace VideoPlayer.Uninstall;

internal static class Program
{
    private const int ExitOk = 0, ExitNotInstalled = 1, ExitCancelled = 2, ExitIncomplete = 3;
    private const string TempFolderPrefix = "ieseo-uninstall-";

    private static int Main(string[] args)
    {
        var options = UninstallOptions.Parse(args);
        return options.RelocatedInstallDirectory is { } installDirectory
            ? Remove(installDirectory, options)
            : Start(options);
    }

    // The running exe is locked, so the first run only asks, closes the player,
    // and hands the deletion to a copy of itself in the temp folder.
    private static int Start(UninstallOptions options)
    {
        var self = Environment.ProcessPath;
        var installDirectory = self is null ? null : Path.GetDirectoryName(self);
        if (installDirectory is null || !File.Exists(InstallManifest.ManifestPath(installDirectory)))
        {
            if (!options.Quiet)
            {
                Dialog.Problem(UninstallCopy.NotInstalled);
            }

            return ExitNotInstalled;
        }

        var running = ProcessCloser.FindInside(installDirectory);
        var purge = options.PurgeData;
        if (!options.Quiet)
        {
            if (!Dialog.Ask(UninstallCopy.Confirm(installDirectory, running.Count > 0), defaultYes: true))
            {
                ProcessCloser.Dispose(running);
                return ExitCancelled;
            }

            purge = Dialog.Ask(UninstallCopy.KeepData(Uninstaller.UserDataDirectory()), defaultYes: false);
        }

        ProcessCloser.Close(running);

        var copyDirectory = Path.Combine(Path.GetTempPath(), TempFolderPrefix + Guid.NewGuid().ToString("N"));
        var copy = Path.Combine(copyDirectory, InstallManifest.UninstallerFileName);
        Directory.CreateDirectory(copyDirectory);
        File.Copy(self!, copy);

        var start = new ProcessStartInfo(copy) { UseShellExecute = false, WorkingDirectory = copyDirectory };
        start.ArgumentList.Add(UninstallOptions.RelocatedFlag);
        start.ArgumentList.Add(installDirectory);
        if (options.Quiet)
        {
            start.ArgumentList.Add(UninstallOptions.QuietFlag);
        }

        if (purge)
        {
            start.ArgumentList.Add(UninstallOptions.PurgeDataFlag);
        }

        Process.Start(start)?.Dispose();
        return ExitOk;
    }

    private static int Remove(string installDirectory, UninstallOptions options)
    {
        var result = Uninstaller.RemoveInstall(installDirectory, Uninstaller.DefaultRetryDelay);
        var dataFailed = options.PurgeData
            && !Uninstaller.RemoveUserData(Uninstaller.UserDataDirectory(), Uninstaller.DefaultRetryDelay);

        var complete = result.Failed.Count == 0 && !dataFailed;
        if (!options.Quiet)
        {
            if (complete)
            {
                Dialog.Info(UninstallCopy.Done(result.InstallFolderRemoved, options.PurgeData));
            }
            else
            {
                Dialog.Problem(UninstallCopy.Incomplete(result.Failed, dataFailed));
            }
        }

        DeleteOwnTempCopy();
        return complete ? ExitOk : ExitIncomplete;
    }

    // A running exe cannot delete itself, so a detached cmd waits for it to exit.
    private static void DeleteOwnTempCopy()
    {
        var self = Environment.ProcessPath;
        var directory = self is null ? null : Path.GetDirectoryName(self);
        if (self is null || directory is null
            || !Path.GetFileName(directory).StartsWith(TempFolderPrefix, StringComparison.Ordinal))
        {
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo("cmd.exe")
            {
                Arguments = $"/c ping -n 3 127.0.0.1 >nul & del /f /q \"{self}\" & rmdir \"{directory}\"",
                UseShellExecute = false,
                CreateNoWindow = true,
                WorkingDirectory = Path.GetTempPath(),
            })?.Dispose();
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
        }
    }
}
