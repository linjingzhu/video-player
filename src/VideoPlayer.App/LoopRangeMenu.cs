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

            var enabled = _session.LoopMenuEnabled;
            item.Header = LoopRange.ItemHeader;
            item.ToolTip = enabled ? null : LoopRange.NeedsMarksHint;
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
