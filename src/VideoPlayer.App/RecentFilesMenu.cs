using System.IO;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using VideoPlayer.Core.Library;
using VideoPlayer.Core.Clip;

namespace VideoPlayer.App;

public partial class MainWindow
{
    [ModuleInitializer]
    internal static void RegisterRecentFilesMenu()
        => ShellMenuHooks.Register(window => window.ApplyRecentMenu());

    // Set back to null when a menu opens. The refresh runs four times a second, and asking the disk about ten files each time
    // stalled the window on a drive that has to wake up.
    private string? _recentMenuKey;

    private void ApplyRecentMenu()
    {
        if (SharedMenusAreOpen)
        {
            return;
        }

        var resumeOffered = _session.Resume.Continue is not null;
        var key = string.Join('\n', _session.Recent.Items.Select(item => item.Path).Prepend(resumeOffered ? "resume" : ""));
        if (key == _recentMenuKey)
        {
            return;
        }

        _recentMenuKey = key;
        var entries = RecentFilesMenu.Build(_session.Recent.Items, File.Exists);
        foreach (var menu in ChromeMenus)
        {
            var parent = FindMenuByTag(menu, "recent");
            if (parent is null)
            {
                continue;
            }

            parent.Items.Clear();
            if (entries.Count == 0)
            {
                var empty = new MenuItem { Header = RecentFilesMenu.EmptyLabel, IsEnabled = false };
                ShellMenuHooks.Style(empty, muted: false);
                parent.Items.Add(empty);
            }

            foreach (var entry in entries)
            {
                var item = new MenuItem
                {
                    Tag = "recent-file",
                    Uid = entry.Path
                };
                ShellMenuHooks.Style(item, entry.Missing);
                ShellMenuHooks.ListName(item, entry.Label, entry.Path);
                item.Click += RecentFile_Click;
                parent.Items.Add(item);
            }

            parent.Items.Add(new Separator());
            var clear = new MenuItem
            {
                Header = RecentFilesMenu.ClearLabel,
                IsEnabled = RecentFilesMenu.CanClear(entries.Count, resumeOffered),
                Tag = "recentClear"
            };
            ShellMenuHooks.Style(clear, muted: false);
            clear.Click += ClearRecent_Click;
            parent.Items.Add(clear);
        }
    }

    private void RecentFile_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not MenuItem { Uid: { Length: > 0 } path })
        {
            return;
        }

        if (!File.Exists(path))
        {
            _session.RemoveRecentFile(path);
            _session.Shell.ClipBanner.Show(ClipBannerKind.Info, RecentFilesMenu.MissingRemoved);
        }
        else
        {
            _session.Open(path);
            ShowMainPage();
        }

        RefreshShell();
    }

    private void ClearRecent_Click(object sender, RoutedEventArgs e)
    {
        _session.ClearRecentFiles();
        RefreshShell();
    }
}
