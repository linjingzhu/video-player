using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using VideoPlayer.Core.Playback;

namespace VideoPlayer.App;

public partial class MainWindow
{
    [ModuleInitializer]
    internal static void RegisterYouTubeListMenu()
        => ShellMenuHooks.Register(window => window.ApplyYouTubeListMenu());

    private void ApplyYouTubeListMenu()
    {
        if (SharedMenusAreOpen)
        {
            return;
        }

        foreach (var menu in ChromeMenus)
        {
            var parent = FindMenuByTag(menu, "youtubeSaved");
            if (parent is null)
            {
                continue;
            }

            parent.Header = YouTubeListSave.SavedHeader;
            parent.Items.Clear();
            var atStart = new MenuItem
            {
                Header = YouTubeListSave.OpenAtStartLabel,
                Tag = "youtube-open-at-start",
                IsCheckable = true,
                IsChecked = _session.OpenYouTubeListAtStart
            };
            ShellMenuHooks.Style(atStart, muted: false);
            atStart.Click += YouTubeOpenAtStart_Click;
            parent.Items.Add(atStart);
            // The setting, then the videos.
            parent.Items.Add(new Separator());
            if (_session.YouTubeList.Items.Count == 0)
            {
                var empty = new MenuItem { Header = YouTubeListSave.EmptyLabel, IsEnabled = false };
                ShellMenuHooks.Style(empty, muted: true);
                parent.Items.Add(empty);
                continue;
            }

            if (_session.YouTubeList.Items.Count > YouTubeListSave.MenuRows)
            {
                var more = new MenuItem { Header = YouTubeListSave.MoreLabel(_session.YouTubeList.Items.Count), IsEnabled = false };
                ShellMenuHooks.Style(more, muted: true);
                parent.Items.Add(more);
            }

            foreach (var item in YouTubeListSave.MenuItems(_session.YouTubeList.Items))
            {
                var entry = new MenuItem { Tag = "youtube-saved", Uid = item.Id };
                ShellMenuHooks.Style(entry, muted: false);
                ShellMenuHooks.ListName(entry, YouTubeListSave.DisplayTitle(item));
                entry.Click += YouTubeSaved_Click;
                parent.Items.Add(entry);
            }
        }
    }
}
