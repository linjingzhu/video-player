using System.Runtime.CompilerServices;
using System.Windows;
using VideoPlayer.Core.Playback;

namespace VideoPlayer.App;

public partial class MainWindow
{
    [ModuleInitializer]
    internal static void RegisterLoopRangeMenu()
        => ShellMenuHooks.Register(window => window.ApplyLoopMenu());

    private void ApplyLoopMenu()
    {
        _session.SyncLoopAvailability();
        foreach (var menu in ChromeMenus)
        {
            var item = FindMenuByTag(menu, "loopRange");
            if (item is null)
            {
                continue;
            }

            foreach (var tag in new[] { "rangeStart", "rangeEnd" })
            {
                if (FindMenuByTag(menu, tag) is { } mark)
                {
                    var open = _session.Current is not null;
                    mark.IsEnabled = open;
                    ShellMenuHooks.Style(mark, muted: !open);
                }
            }

            var enabled = _session.LoopMenuEnabled;
            item.Header = LoopRange.ItemHeader;
            item.IsEnabled = enabled;
            item.IsCheckable = enabled;
            item.IsChecked = enabled && _session.LoopEnabled;
            ShellMenuHooks.Style(item, muted: !enabled);
            if (FindMenuByTag(menu, "clearRange") is { } clear)
            {
                clear.IsEnabled = _session.HasRange;
                ShellMenuHooks.Style(clear, muted: !_session.HasRange);
            }
        }
    }

    private void LoopRange_Click(object sender, RoutedEventArgs e)
    {
        _session.ToggleLoopRange();
        RefreshShell();
    }

    private void ClearRange_Click(object sender, RoutedEventArgs e)
    {
        _session.ClearRange();
        RefreshShell();
    }

    private void LoopPlayback_Click(object sender, RoutedEventArgs e)
    {
        _session.TogglePlaybackLoop();
        RefreshShell();
    }
}
