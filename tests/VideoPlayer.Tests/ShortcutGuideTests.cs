using System.Text.RegularExpressions;
using VideoPlayer.Core.Playback;
using VideoPlayer.Core.Shell;

namespace VideoPlayer.Tests;

// Answers: does the 단축키 sheet (F1) list every key the window's switch handles, and are the keyboard routes added for the
// usability review (Shift+F10 / Menu key, F1, Ctrl+O, Ctrl+U) wired in the key handler with a visible hint?
// Whether the sheet reads well is for people to judge.
public class ShortcutGuideTests
{
    // Handled key in the switch -> the text of its row in the guide.
    private static readonly Dictionary<string, string> GuideKeyFor = new()
    {
        ["Space"] = "Space",
        ["Left"] = "←",
        ["Right"] = "→",
        ["Up"] = "↑",
        ["Down"] = "↓",
        ["I"] = "I / O",
        ["O"] = "I / O",
        ["R"] = "R",
        ["Delete"] = "Delete",
        ["P"] = "P",
        ["T"] = "T",
        ["L"] = "L",
        ["Escape"] = "Esc",
        ["Enter"] = "Enter / F11",
        ["F11"] = "Enter / F11",
        ["M"] = "M",
        ["C"] = "X · C · Z",
        ["V"] = "V",
        ["X"] = "X · C · Z",
        ["Z"] = "X · C · Z"
    };

    [Fact]
    public void Every_key_in_the_switch_has_a_row_in_the_shortcut_guide()
    {
        var code = ReadRepoFile(Path.Combine("src", "VideoPlayer.App", "MainWindow.xaml.cs"));
        var from = code.IndexOf("switch (e.Key)", StringComparison.Ordinal);
        Assert.True(from > 0);
        var handled = Regex.Matches(code[from..], @"case Key\.(\w+)").Select(match => match.Groups[1].Value).ToHashSet();
        var rows = ShortcutGuide.Entries.Select(entry => entry.Keys).ToList();

        foreach (var key in handled)
        {
            Assert.True(GuideKeyFor.TryGetValue(key, out var text), $"key {key} is handled but this test has no guide text for it");
            Assert.Contains(rows, row => row.Contains(text!, StringComparison.Ordinal));
        }
    }

    [Theory]
    [InlineData("Ctrl+Shift+C")]
    [InlineData("Ctrl+O")]
    [InlineData("Ctrl+U")]
    [InlineData("Ctrl+Z")]
    [InlineData("Alt+↑ / ↓")]
    [InlineData("Shift+F10")]
    [InlineData("F1")]
    public void Keys_handled_before_the_switch_are_listed(string keys)
        => Assert.Contains(ShortcutGuide.Entries, entry => entry.Keys == keys);

    [Fact]
    public void Keyboard_routes_are_handled_and_named_in_the_menu()
    {
        var code = ReadRepoFile(Path.Combine("src", "VideoPlayer.App", "MainWindow.xaml.cs"));
        Assert.Contains("pressed == Key.F10 && Keyboard.Modifiers == ModifierKeys.Shift", code, StringComparison.Ordinal);
        Assert.Contains("pressed == Key.Apps", code, StringComparison.Ordinal);
        Assert.Contains("pressed == Key.F1", code, StringComparison.Ordinal);
        Assert.Contains("e.Key is Key.O or Key.U", code, StringComparison.Ordinal);

        var xaml = ReadRepoFile(Path.Combine("src", "VideoPlayer.App", "MainWindow.xaml"));
        Assert.Contains("Header=\"파일 열기…\" InputGestureText=\"Ctrl+O\"", xaml, StringComparison.Ordinal);
        Assert.Contains("Header=\"주소로 열기\" InputGestureText=\"Ctrl+U\"", xaml, StringComparison.Ordinal);
        Assert.Contains("Header=\"단축키 보기\" InputGestureText=\"F1\"", xaml, StringComparison.Ordinal);
        Assert.Contains(UiCopy.FullMenuHint.Replace("전체 메뉴: ", ""), xaml, StringComparison.Ordinal);
    }

    [Fact]
    public void The_shortcuts_row_sits_after_hdr_and_before_quit()
    {
        Assert.True(MenuOrder.Rank("sep:hdr", 0) < MenuOrder.Rank("shortcuts", 0));
        Assert.True(MenuOrder.Rank("shortcuts", 99) < MenuOrder.Rank("프로그램 종료", 0));
    }

    [Theory]
    [InlineData("", null)]
    [InlineData("   ", null)]
    [InlineData("abc", UiCopy.OpenUrlNotHttp)]
    [InlineData("ftp://example.com/a.mp4", UiCopy.OpenUrlNotHttp)]
    [InlineData("https://user:pass@example.com/a.mp4", UiCopy.OpenUrlNoLogin)]
    [InlineData("https://example.com/a.mp4", null)]
    public void Url_dialog_gives_the_real_reason_and_only_for_a_typed_address_it_cannot_open(string text, string? reason)
    {
        var state = new OpenUrlDialogState();
        state.SetText(text);
        Assert.Equal(reason ?? state.Example, state.Hint);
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

// Answers: while a YouTube address is loading, does the window title read 불러오는 중… instead of mpv's placeholder
// (the address's last segment), as the README says? It does not answer when mpv delivers the real title.
public class YouTubeLoadingTitleTests
{
    [Theory]
    [InlineData("watch?v=jNQXAC9IVRw", "https://www.youtube.com/watch?v=jNQXAC9IVRw")]
    [InlineData("jNQXAC9IVRw", "https://youtu.be/jNQXAC9IVRw")]
    [InlineData("jNQXAC9IVRw", "https://www.youtube.com/shorts/jNQXAC9IVRw/")]
    public void Mpv_placeholder_title_is_not_shown(string mediaTitle, string url)
        => Assert.Equal(UiCopy.YouTubeLoadingTitle, VideoPlayer.Core.Playback.YouTubeTitle.Display(mediaTitle, url));

    [Fact]
    public void Real_title_is_shown()
        => Assert.Equal("Me at the zoo", VideoPlayer.Core.Playback.YouTubeTitle.Display("Me at the zoo", "https://www.youtube.com/watch?v=jNQXAC9IVRw"));

    [Theory]
    [InlineData("watch?v=jNQXAC9IVRw")]
    [InlineData("jNQXAC9IVRw")]
    [InlineData("https://rr1---sn.googlevideo.com/videoplayback?id=1")]
    [InlineData("")]
    public void Real_title_is_kept_when_a_placeholder_comes_later(string later)
    {
        // Seen on the real app: the title showed, then went back to 불러오는 중… and the download was named after it.
        const string url = "https://www.youtube.com/watch?v=jNQXAC9IVRw";
        Assert.Equal("Me at the zoo", VideoPlayer.Core.Playback.YouTubeTitle.Keep("Me at the zoo", later, url));
    }

    [Fact]
    public void A_real_title_replaces_a_placeholder_or_an_older_title()
    {
        const string url = "https://www.youtube.com/watch?v=jNQXAC9IVRw";
        Assert.Equal("Me at the zoo", VideoPlayer.Core.Playback.YouTubeTitle.Keep("watch?v=jNQXAC9IVRw", "Me at the zoo", url));
        Assert.Equal("New title", VideoPlayer.Core.Playback.YouTubeTitle.Keep("Me at the zoo", "New title", url));
    }

    [Fact]
    public void Title_survives_the_reload_of_the_same_link()
    {
        // Order seen on the real app when hardware decoding is refused: start, placeholder, title, start again, placeholder, title.
        const string url = "https://www.youtube.com/watch?v=jNQXAC9IVRw";
        var tracker = new VideoPlayer.Core.Playback.MediaTitleTracker();
        tracker.Open();
        tracker.FileStarted();
        tracker.Report("watch?v=jNQXAC9IVRw", url);
        Assert.Equal(UiCopy.YouTubeLoadingTitle, VideoPlayer.Core.Playback.YouTubeTitle.Display(tracker.Title, url));
        tracker.Report("Me at the zoo", url);
        tracker.FileStarted();
        tracker.Report("watch?v=jNQXAC9IVRw", url);
        Assert.Equal("Me at the zoo", tracker.Title);
    }

    [Fact]
    public void A_title_report_from_the_previous_file_is_dropped()
    {
        const string next = "https://www.youtube.com/watch?v=BBBBBBBBBBB";
        var tracker = new VideoPlayer.Core.Playback.MediaTitleTracker();
        tracker.Open();
        tracker.FileStarted();
        tracker.Report("Me at the zoo", "https://www.youtube.com/watch?v=jNQXAC9IVRw");

        tracker.Open();
        Assert.Null(tracker.Title);
        tracker.Report("Me at the zoo", next); // still queued from the previous video
        Assert.Null(tracker.Title);
        tracker.FileStarted();
        tracker.Report("watch?v=BBBBBBBBBBB", next);
        Assert.Equal(UiCopy.YouTubeLoadingTitle, VideoPlayer.Core.Playback.YouTubeTitle.Display(tracker.Title, next));
        tracker.Report("Second video", next);
        Assert.Equal("Second video", tracker.Title);
    }

    [Fact]
    public void A_file_title_follows_mpv_and_ignores_blanks()
    {
        var tracker = new VideoPlayer.Core.Playback.MediaTitleTracker();
        tracker.Open();
        tracker.FileStarted();
        tracker.Report("clip.mp4", null);
        tracker.Report("", null);
        Assert.Equal("clip.mp4", tracker.Title);
        tracker.Report("Tagged title", null);
        Assert.Equal("Tagged title", tracker.Title);
    }
}

// Answers: does every playlist row carry its title as its accessible name, and does the playing row say so?
// It does not answer how a screen reader announces it.
public class PlaylistRowNameTests
{
    [Fact]
    public void Rows_are_named_and_the_playing_row_is_marked()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        string? code = null;
        while (dir is not null && code is null)
        {
            var candidate = Path.Combine(dir.FullName, "src", "VideoPlayer.App", "MainWindow.xaml.cs");
            code = File.Exists(candidate) ? File.ReadAllText(candidate) : null;
            dir = dir.Parent;
        }

        Assert.NotNull(code);
        Assert.Contains("AutomationProperties.SetName(item, playing ? $\"{UiCopy.NowPlaying} · {label}\" : label)", code, StringComparison.Ordinal);
        Assert.Contains("Material.PlayArrow", code, StringComparison.Ordinal);
        Assert.Equal("재생 중", UiCopy.NowPlaying);
    }
}
