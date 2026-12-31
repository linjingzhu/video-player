using System.Text.RegularExpressions;
using System.Xml.Linq;
using VideoPlayer.Core.Library;

namespace VideoPlayer.Tests;

// Answers: do the menus show names as they are, is what a grey row says true, and do the quick menu's actions leave the page and the picture
// as they promise? Read from the source, because the window needs Windows; the picture tour (ScreenProbe) opens the real menus.
public class MenuRowTests
{
    private static readonly XNamespace Wpf = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static string App(string file) => RepoSources.Read("src/VideoPlayer.App/" + file).Replace("\r\n", "\n");

    private static string Method(string file, string name)
    {
        var code = App(file);
        var start = code.IndexOf($"void {name}(", StringComparison.Ordinal);
        Assert.True(start > 0, name);
        return code[start..code.IndexOf("\n    }\n", start, StringComparison.Ordinal)];
    }

    [Fact]
    public void Rows_named_after_files_chapters_and_tracks_use_one_helper()
    {
        var helper = Method("ShellMenuHooks.cs", "ListName");
        Assert.Contains("MaxWidth = 420", helper, StringComparison.Ordinal);
        Assert.Contains("TextTrimming = TextTrimming.CharacterEllipsis", helper, StringComparison.Ordinal);
        Assert.Contains("StringInfo.ParseCombiningCharacters(name)", helper, StringComparison.Ordinal);
        Assert.Contains("AutomationProperties.SetName(item, name);", helper, StringComparison.Ordinal);
        // In one line a long path found no room beside the menu: it lay over the menu, and its end was cut.
        Assert.Contains("(path ?? (cut < name.Length ? name : null)) is { } whole", helper, StringComparison.Ordinal);
        Assert.Contains("Text = whole, Foreground = MenuForeground, TextWrapping = TextWrapping.Wrap, MaxWidth = 420", helper, StringComparison.Ordinal);
        Assert.Contains("AutomationProperties.SetHelpText(item, whole);", helper, StringComparison.Ordinal);
        Assert.Contains("ToolTipService.SetPlacement(item, PlacementMode.Right);", Method("ShellMenuHooks.cs", "Tip"), StringComparison.Ordinal);

        Assert.Contains("ShellMenuHooks.ListName(item, entry.Label, entry.Path);", App("RecentFilesMenu.cs"), StringComparison.Ordinal);
        Assert.Contains("ShellMenuHooks.ListName(item, entry.Label);", App("ChapterMenu.cs"), StringComparison.Ordinal);
        Assert.Contains("ShellMenuHooks.ListName(item, AudioTrackMenu.Label(tracks[i], i));", App("AudioTrackMenu.cs"), StringComparison.Ordinal);
        var subtitles = Method("MainWindow.QuickMenu.cs", "AddQuickSubtitleGroup");
        Assert.Contains("ShellMenuHooks.ListName(choice, row.Label, row.Path);", subtitles, StringComparison.Ordinal);
        Assert.Contains("ShellMenuHooks.ListName(choice, label);", subtitles, StringComparison.Ordinal);
        // 자막 언어 says 한국어 where the file says "kor", as 음성 does.
        Assert.Contains("AudioTrackMenu.LanguageName(track.Language), track.Title", subtitles, StringComparison.Ordinal);
    }

    [Fact]
    public void An_empty_recent_list_says_so_and_offers_nothing_to_clear()
    {
        var menu = Method("RecentFilesMenu.cs", "ApplyRecentMenu");
        Assert.Contains($"{nameof(RecentFilesMenu)}.{nameof(RecentFilesMenu.EmptyLabel)}, IsEnabled = false", menu, StringComparison.Ordinal);
        Assert.Contains("IsEnabled = RecentFilesMenu.CanClear(entries.Count, resumeOffered),", menu, StringComparison.Ordinal);
        Assert.False(RecentFilesMenu.CanClear(0, resumeOffered: false));
    }

    [Fact]
    public void Choosing_a_ratio_ends_the_stretched_picture_and_no_ratio_is_ticked_before()
    {
        var aspect = Method("MainWindow.QuickMenu.cs", "ShowQuickAspectMenu");
        Assert.Contains("_session.SetFitMode(FitModes.Contain);", aspect, StringComparison.Ordinal);
        Assert.Contains("_session.FitMode != FitModes.Cover && _quickAspectRatio == ratio", aspect, StringComparison.Ordinal);
        // Only this mode lets mpv drop the ratio. If another one does it too, the ratio menu has to end that one as well.
        var engine = App("Playback/MpvMediaEngine.cs");
        Assert.Single(Regex.Matches(engine, "keepaspect\"[^;]*\"no\""));
    }

    [Fact]
    public void The_quick_menu_leaves_the_folder_page_only_for_what_changes_the_picture()
    {
        const string file = "MainWindow.QuickMenu.cs";
        Assert.DoesNotContain("ShowMainPage", Method(file, "ToggleQuickMenu"), StringComparison.Ordinal);
        Assert.Contains("ShowMainPage();", Method(file, "ShowQuickAspectMenu"), StringComparison.Ordinal);
        Assert.Contains("ShowMainPage();", Method(file, "ShowQuickAdjustmentMenu"), StringComparison.Ordinal);
        Assert.Matches(@"AddQuickFitChoices\(menu\);\s*menu\.Items\.Add\(new Separator\(\)\);", Method(file, "ShowQuickAdjustmentMenu"));
    }

    [Theory]
    [InlineData("saveAs", "유튜브 다운로드 사용")]
    [InlineData("youtubeSection", "_session.LoopMenuEnabled ? \"끝이 시작보다 1초 이상 뒤여야 함\" : \"시작·끝을 먼저 표시\"")]
    [InlineData("audio", "loading ? \"불러온 뒤 사용\"")]
    [InlineData("chapters", "loading ? \"불러온 뒤 사용\" : \"챕터 없음\"")]
    // The row below it does the same for YouTube, so the grey one names it.
    [InlineData("clip", "_session.IsYouTube ? \"유튜브는 구간 다운로드 사용\" : FileVideoOnly")]
    // "첫 번째 영상" and "마지막 영상" were said of a video that stands in no list at all.
    [InlineData("prev", "NoNeighbours ?? \"첫 번째 영상\"")]
    [InlineData("next", "NoNeighbours ?? \"마지막 영상\"")]
    public void A_grey_row_says_what_is_true_for_a_YouTube_video(string tag, string reason)
    {
        var code = App("MenuReasons.cs");
        var line = Regex.Match(code[code.IndexOf("string DisabledReason(", StringComparison.Ordinal)..], $"\"{tag}\" => (?:[^,]|,(?!\n))*,\n").Value;
        Assert.Contains(reason, line, StringComparison.Ordinal);
    }

    [Fact]
    public void The_quick_panel_is_round_and_its_close_button_touches_no_tile()
    {
        var panel = XDocument.Parse(App("QuickMenuPanel.xaml"));
        Assert.Equal("8", (string?)panel.Root!.Elements(Wpf + "Border").Single().Attribute("CornerRadius"));

        var buttons = panel.Descendants(Wpf + "Button").ToList();
        var close = buttons.Single(button => (string?)button.Attribute("Click") == "Close_Click");
        Assert.Equal("7", (string?)close.Attribute("Grid.Column"));
        Assert.Single(buttons, button => (string?)button.Attribute("Grid.Column") == "7");
        Assert.Equal(8, panel.Descendants(Wpf + "ColumnDefinition").Count());

        // The later trigger wins: the tile under the pointer is the brightest one, also when another tile has the keyboard.
        var tile = panel.Descendants(Wpf + "Style").Single(style => (string?)style.Attribute(X + "Key") == "QuickTile");
        var triggers = tile.Descendants(Wpf + "Trigger").Select(trigger => (string?)trigger.Attribute("Property")).ToList();
        Assert.True(triggers.IndexOf("IsKeyboardFocused") < triggers.IndexOf("IsMouseOver"));
        Assert.Contains("PlayerKeyboardFocus", tile.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Tile_tooltips_name_what_the_tile_opens()
    {
        var settings = XDocument.Parse(App("QuickMenuPanel.xaml")).Descendants(Wpf + "Button")
            .Single(button => (string?)button.Attribute("Tag") == "Settings");
        Assert.Equal("다음 화 자동 재생, 이동 간격", (string?)settings.Attribute("ToolTip"));
        var code = App("QuickMenuPanel.xaml.cs");
        Assert.Contains("캡처 장수, 간격, 형식 및 저장 폴더", code, StringComparison.Ordinal);
        Assert.DoesNotContain("포맷", code, StringComparison.Ordinal);
        // 자막 편집 asked for a subtitle file also when no video, or a YouTube video, was open.
        Assert.Matches("SubtitleEditTile.ToolTip = SubtitleEditTile.IsEnabled \\?[^;]*isYouTube \\?[^;]*hasMedia \\?[^;]*\"영상을 먼저 열어 주세요.\";", code);
    }
}
