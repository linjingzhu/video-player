using System.Text.RegularExpressions;

namespace VideoPlayer.Tests;

// Answers: does every key the window handles appear as hint text where its action is, and does every hint name a handled key?
// Whether the hint is placed well is for people to judge.
public class KeyHintTests
{
    // Handled key -> the text a hint for it contains.
    private static readonly Dictionary<string, string> HintFor = new()
    {
        ["Space"] = "(Space)",
        ["Left"] = "(←)",
        ["Right"] = "(→)",
        ["Up"] = "↑",
        ["Down"] = "↓",
        ["I"] = "(I)",
        ["O"] = "(O)",
        ["R"] = "InputGestureText=\"R\"",
        ["Delete"] = "InputGestureText=\"Delete\"",
        ["P"] = "InputGestureText=\"P\"",
        ["T"] = "InputGestureText=\"T\"",
        ["L"] = "(L)",
        ["Escape"] = "(Esc)",
        ["Enter"] = "Enter / F11",
        ["F11"] = "Enter / F11",
        ["M"] = "(M)",
        ["C"] = "X · C · Z",
        ["V"] = "InputGestureText=\"V\"",
        ["X"] = "X · C · Z",
        ["Z"] = "X · C · Z"
    };

    [Fact]
    public void Every_handled_key_has_a_hint_text_and_every_hint_key_is_handled()
    {
        var code = ReadRepoFile(Path.Combine("src", "VideoPlayer.App", "MainWindow.xaml.cs"));
        var from = code.IndexOf("switch (e.Key)", StringComparison.Ordinal);
        Assert.True(from > 0);
        var handled = Regex.Matches(code[from..], @"case Key\.(\w+)")
            .Select(match => match.Groups[1].Value)
            .ToHashSet();
        Assert.NotEmpty(handled);

        var hints = ReadRepoFile(Path.Combine("src", "VideoPlayer.App", "MainWindow.xaml"))
            + ReadRepoFile(Path.Combine("src", "VideoPlayer.App", "MainWindow.xaml.cs"))
            + ReadRepoFile(Path.Combine("src", "VideoPlayer.App", "MainWindow.Clip.cs"));

        foreach (var key in handled)
        {
            Assert.True(HintFor.TryGetValue(key, out var token), $"key {key} is handled but the test has no hint token for it");
            Assert.True(hints.Contains(token!, StringComparison.Ordinal), $"key {key} is handled but no hint contains '{token}'");
        }

        // The reverse: a hint table entry for a key that is no longer handled is stale.
        foreach (var key in HintFor.Keys)
        {
            Assert.True(handled.Contains(key), $"hint token for {key} remains but the key is not handled");
        }
    }

    [Fact]
    public void Play_button_keeps_a_short_accessible_name_while_its_tooltip_names_the_key()
    {
        var code = ReadRepoFile(Path.Combine("src", "VideoPlayer.App", "MainWindow.xaml.cs"));
        Assert.Contains("\" (Space)\"", code, StringComparison.Ordinal);
        Assert.Contains("SetName(PlayButton, shell.IsPaused ? \"재생\" : \"일시정지\")", code, StringComparison.Ordinal);
    }

    private static string ReadRepoFile(string relative)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, relative);
            if (File.Exists(candidate))
            {
                return File.ReadAllText(candidate);
            }

            dir = dir.Parent;
        }

        throw new FileNotFoundException(relative);
    }
}
