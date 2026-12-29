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
            if (_session.YouTubeList.Items.Count == 0)
            {
                var empty = new MenuItem { Header = YouTubeListSave.EmptyLabel, IsEnabled = false };
                ShellMenuHooks.Style(empty, muted: true);
                parent.Items.Add(empty);
                continue;
            }

            foreach (var item in _session.YouTubeList.Items.Take(YouTubeListSave.MenuRows))
            {
                var title = YouTubeListSave.DisplayTitle(item);
                var entry = new MenuItem
                {
                    // In a TextBlock, so an underscore in a video title is not taken for an access key.
                    Header = new TextBlock { Text = title, MaxWidth = 420, TextTrimming = TextTrimming.CharacterEllipsis },
                    ToolTip = title,
                    Tag = "youtube-saved",
                    Uid = item.Id
                };
                System.Windows.Automation.AutomationProperties.SetName(entry, title);
                ShellMenuHooks.Style(entry, muted: false);
                entry.Click += YouTubeSaved_Click;
                parent.Items.Add(entry);
            }

            if (_session.YouTubeList.Items.Count > YouTubeListSave.MenuRows)
            {
                var more = new MenuItem { Header = YouTubeListSave.MoreLabel(_session.YouTubeList.Items.Count), IsEnabled = false };
                ShellMenuHooks.Style(more, muted: true);
                parent.Items.Add(more);
            }
        }
    }
}
