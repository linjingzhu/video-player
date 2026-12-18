using VideoPlayer.Core.Shell;

namespace VideoPlayer.Tests;

public class MenuOrderTests
{
    [Fact]
    public void Shared_menu_is_grouped_open_playback_view_text_range_hdr_and_quit_last()
    {
        var arranged = MenuOrder.Arrange(
        [
            "프로그램 종료",
            "capture",
            "hdrOff",
            "clip",
            "sep:hdr",
            "youtube",
            "speed",
            "sep:play",
            "skipBack",
            "fit",
            "recent",
            "주소로 열기",
            "sep:file",
            "loopRange",
            "파일 열기…",
            "clearRange",
            "sep:range",
            "next",
            "captions",
            "sep:text",
            "chapters",
            "sep:view",
            "폴더 열기",
            "새 항목"
        ]);

        Assert.Equal(
            [
                "파일 열기…",
                "주소로 열기",
                "폴더 열기",
                "recent",
                "youtube",
                "sep:file",
                "next",
                "skipBack",
                "speed",
                "sep:play",
                "fit",
                "chapters",
                "sep:view",
                "captions",
                "sep:text",
                "loopRange",
                "clearRange",
                "clip",
                "capture",
                "sep:range",
                "hdrOff",
                "sep:hdr",
                "새 항목",
                "프로그램 종료"
            ],
            arranged);
    }

    [Fact]
    public void Every_item_and_separator_in_the_main_menu_xaml_has_a_place_in_the_order()
    {
        var xaml = ReadRepoFile(System.IO.Path.Combine("src", "VideoPlayer.App", "MainWindow.xaml"));
        var from = xaml.IndexOf("<ContextMenu ", StringComparison.Ordinal);
        var to = xaml.IndexOf("</ContextMenu>", StringComparison.Ordinal);
        var menu = xaml[from..to];

        // Top-level entries only: their tag or header is the key the order uses.
        var keys = new List<string>();
        var depth = 0;
        foreach (System.Text.RegularExpressions.Match element in System.Text.RegularExpressions.Regex.Matches(menu, @"<(/?)(MenuItem|Separator)\b([^>]*?)(/?)>"))
        {
            var closing = element.Groups[1].Value == "/";
            var selfClosing = element.Groups[4].Value == "/";
            if (!closing && depth == 0)
            {
                var attrs = element.Groups[3].Value;
                var tag = System.Text.RegularExpressions.Regex.Match(attrs, "Tag=\"([^\"]+)\"");
                var header = System.Text.RegularExpressions.Regex.Match(attrs, "Header=\"([^\"]+)\"");
                keys.Add(tag.Success ? tag.Groups[1].Value : header.Groups[1].Value);
            }

            if (element.Groups[2].Value == "MenuItem")
            {
                if (closing)
                {
                    depth--;
                }
                else if (!selfClosing)
                {
                    depth++;
                }
            }
        }

        Assert.True(keys.Count > 25);
        Assert.Equal(keys, MenuOrder.Arrange(keys));
        Assert.Equal("프로그램 종료", keys[^1]);
        Assert.Equal(keys.Count, keys.Distinct().Count());
    }

    private static string ReadRepoFile(string relative)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = System.IO.Path.Combine(dir.FullName, relative);
            if (File.Exists(candidate))
            {
                return File.ReadAllText(candidate);
            }

            dir = dir.Parent;
        }

        throw new FileNotFoundException(relative);
    }
}
