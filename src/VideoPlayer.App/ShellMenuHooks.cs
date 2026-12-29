using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using VideoPlayer.Core.Shell;

namespace VideoPlayer.App;

internal static class ShellMenuHooks
{
    private static readonly List<Action<MainWindow>> Hooks = [];

    internal static Brush MenuBackground => Tokens.Brush("SkinASurfaceBrush");
    internal static Brush MenuForeground => Tokens.Brush("SkinATextBrush");
    internal static Brush MenuMuted => Tokens.Brush("SkinAPressedAccentBrush");

    internal static void Register(Action<MainWindow> hook) => Hooks.Add(hook);

    internal static void Apply(MainWindow window)
    {
        foreach (var hook in Hooks)
        {
            hook(window);
        }

        if (!window.SharedMenusAreOpen)
        {
            window.ArrangeSharedMenus();
        }
    }

    internal static void Style(MenuItem item, bool muted)
    {
        item.Background = MenuBackground;
        item.Foreground = muted ? MenuMuted : MenuForeground;
    }

    // A tooltip under the pointer would cover the rows below; beside the menu it covers none.
    internal static void Tip(MenuItem item, object? content)
    {
        item.ToolTip = content;
        ToolTipService.SetPlacement(item, PlacementMode.Right);
        ToolTipService.SetHorizontalOffset(item, 8);
    }

    // A row that carries the name of a file, a chapter or a track. A long name gives way in the middle, because names in one list often
    // differ only at their end (".ko.srt" and ".en.srt", the episode, "(없음)"); the tooltip has the whole name, or the path. Call it after Style.
    internal static void ListName(MenuItem item, string name, string? path = null)
    {
        // Thirty-two letters fit whatever the script. A space at the end of a text is not drawn, so the cut goes in front of it.
        var letters = StringInfo.ParseCombiningCharacters(name);
        var cut = letters.Length > 32 ? letters[^12] : name.Length;
        while (cut > 0 && cut < name.Length && char.IsWhiteSpace(name[cut - 1]))
        {
            cut--;
        }

        var start = new TextBlock { Text = name[..cut], Foreground = item.Foreground, TextTrimming = TextTrimming.CharacterEllipsis };
        var end = new TextBlock { Text = name[cut..], Foreground = item.Foreground };
        DockPanel.SetDock(end, Dock.Right);
        item.Header = new DockPanel { MaxWidth = 420, HorizontalAlignment = HorizontalAlignment.Left, Children = { end, start } };
        System.Windows.Automation.AutomationProperties.SetName(item, name);
        if ((path ?? (cut < name.Length ? name : null)) is { } whole)
        {
            // In one line a long path finds no room beside the menu: WPF lays it over the menu and cuts its end. A screen reader reads a tooltip
            // only when it is a plain string, so it gets the text as help text.
            Tip(item, new TextBlock { Text = whole, Foreground = MenuForeground, TextWrapping = TextWrapping.Wrap, MaxWidth = 420 });
            System.Windows.Automation.AutomationProperties.SetHelpText(item, whole);
        }
    }
}

public partial class MainWindow
{
    internal ContextMenu[] ChromeMenus
        => new ContextMenu?[] { QuickMenuButton.ContextMenu, HamburgerButton.ContextMenu }
            .OfType<ContextMenu>()
            .ToArray();

    internal bool SharedMenusAreOpen => ChromeMenus.Any(menu => menu.IsOpen) || _quickActionMenu is { IsOpen: true };

    internal void ArrangeSharedMenus()
    {
        foreach (var menu in ChromeMenus)
        {
            ArrangeMenu(menu);
        }
    }

    private static void ArrangeMenu(ContextMenu? menu)
    {
        if (menu is null || menu.Items.Count < 2)
        {
            return;
        }

        var snapshot = menu.Items.Cast<object>().ToList();
        var keys = snapshot.Select((item, index) => MenuKey(item, index)).ToList();
        var arranged = MenuOrder.Arrange(keys);
        if (keys.SequenceEqual(arranged))
        {
            return;
        }

        var ranked = snapshot
            .Select((item, index) => (item, index, rank: MenuOrder.Rank(keys[index], index)))
            .OrderBy(entry => entry.rank)
            .ThenBy(entry => entry.index)
            .ToList();
        menu.Items.Clear();
        foreach (var entry in ranked)
        {
            menu.Items.Add(entry.item);
        }
    }

    private static string MenuKey(object item, int index)
        => item switch
        {
            MenuItem { Tag: string tag } when tag.Length > 0 => tag,
            MenuItem { Header: string header } when header.Length > 0 => header,
            Separator { Tag: string tag } when tag.Length > 0 => tag,
            _ => $"#{index}"
        };
}
