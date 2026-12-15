using System.Text.RegularExpressions;

namespace VideoPlayer.Tests;

public class UiWiringTests
{
    private static readonly Regex EventBinding = new(
        @"\b(?<event>\w*(?:Click|Closing|Changed|Delta|Down|Up|Move|Wheel|Requested))=""(?<handler>\w+)""",
        RegexOptions.CultureInvariant);

    [Fact]
    public void Every_xaml_event_names_a_code_behind_method()
    {
        var appDir = RepoSources.AppDirectory();
        var methods = new HashSet<string>(StringComparer.Ordinal);
        foreach (var file in Directory.GetFiles(appDir, "*.cs", SearchOption.AllDirectories))
        {
            foreach (Match method in Regex.Matches(
                         File.ReadAllText(file),
                         @"\b(?:private|internal|public|protected)\s+(?:static\s+)?[\w<>\[\]?.,\s]+\s+(?<name>\w+)\s*\("))
            {
                methods.Add(method.Groups["name"].Value);
            }
        }

        var missing = new List<string>();
        foreach (var xaml in Directory.GetFiles(appDir, "*.xaml", SearchOption.AllDirectories))
        {
            foreach (Match binding in EventBinding.Matches(File.ReadAllText(xaml)))
            {
                var handler = binding.Groups["handler"].Value;
                if (!methods.Contains(handler))
                {
                    missing.Add($"{Path.GetFileName(xaml)} {binding.Groups["event"].Value}={handler}");
                }
            }
        }

        Assert.Empty(missing);
    }

    [Fact]
    public void Quick_menu_and_hamburger_bind_the_same_clicks_in_the_same_order()
    {
        var xaml = RepoSources.Read(Path.Combine("src", "VideoPlayer.App", "MainWindow.xaml"));
        var menus = Regex.Matches(xaml, @"<ContextMenu\b[\s\S]*?</ContextMenu>");
        Assert.Single(menus);
        Assert.Contains("x:Key=\"MainContextMenu\"", xaml, StringComparison.Ordinal);
        Assert.Contains("x:Shared=\"False\"", xaml, StringComparison.Ordinal);
        Assert.Equal(2, Regex.Matches(xaml, @"ContextMenu=""\{StaticResource MainContextMenu\}""").Count);
        Assert.NotEmpty(Clicks(menus[0].Value));
    }

    [Fact]
    public void The_chrome_menu_pair_is_named_in_one_place()
    {
        var sources = Directory.GetFiles(RepoSources.AppDirectory(), "*.cs", SearchOption.AllDirectories)
            .Where(path => !path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                           && !path.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .ToDictionary(path => path, File.ReadAllText);

        var naming = sources.Where(pair => pair.Value.Contains("HamburgerButton.ContextMenu", StringComparison.Ordinal)).ToList();
        var only = Assert.Single(naming);
        Assert.EndsWith("ShellMenuHooks.cs", only.Key, StringComparison.Ordinal);

        var users = sources.Count(pair => Regex.IsMatch(pair.Value, @"foreach \(var menu in ChromeMenus\)"));
        Assert.True(users >= 7, $"expected the menu hooks to iterate ChromeMenus, found {users} files");
    }

    [Fact]
    public void Stateful_menu_commands_are_tagged_on_both_menus()
    {
        var xaml = RepoSources.Read(Path.Combine("src", "VideoPlayer.App", "MainWindow.xaml"));
        var menus = Regex.Matches(xaml, @"<ContextMenu\b[\s\S]*?</ContextMenu>");
        var code = RepoSources.MainWindowCode();
        foreach (var menu in menus.Cast<Match>())
        {
            Assert.Contains("Tag=\"captions\"", menu.Value, StringComparison.Ordinal);
            Assert.Contains("Tag=\"subtitles\"", menu.Value, StringComparison.Ordinal);
            Assert.Contains("Tag=\"skipToHere\"", menu.Value, StringComparison.Ordinal);
        }

        Assert.Contains("SetMenuChecked(menu, \"captions\"", code, StringComparison.Ordinal);
        Assert.Contains("SetMenuEnabled(menu, \"subtitles\"", code, StringComparison.Ordinal);
        Assert.Contains("SetMenuEnabled(menu, \"skipToHere\"", code, StringComparison.Ordinal);
    }

    private static string[] Clicks(string menu)
        => Regex.Matches(menu, @"Click=""(\w+)""").Select(match => match.Groups[1].Value).ToArray();
}
