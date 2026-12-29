using System.Text.RegularExpressions;

namespace VideoPlayer.Tests;

// Answers: do the cleanup rules hold in the source — no skip family, no dead transport buttons, no noisy slider helpers,
// open-file and playlist reachable while the controller floats? Whether it feels right is for a person to judge.
public class UiCleanupTests
{
    private static string Read(params string[] path) => RepoSources.Read(Path.Combine(path));

    [Fact]
    public void The_intro_recap_credits_skip_family_is_gone_from_the_menus_and_the_shell()
    {
        var xaml = Read("src", "VideoPlayer.App", "MainWindow.xaml");
        var code = RepoSources.MainWindowCode();
        foreach (var gone in new[] { "SkipCapsule", "skipToHere", "skipAuto", "SkipCancel" })
        {
            Assert.DoesNotContain(gone, xaml, StringComparison.Ordinal);
            Assert.DoesNotContain(gone, code, StringComparison.Ordinal);
        }

        var order = Read("src", "VideoPlayer.Core", "Shell", "MenuOrder.cs");
        Assert.DoesNotContain("skipToHere", order, StringComparison.Ordinal);
        Assert.Throws<FileNotFoundException>(() => RepoSources.Find(Path.Combine("src", "VideoPlayer.Core", "Skip", "SkipDetector.cs")));
    }

    [Fact]
    public void Transport_buttons_are_disabled_while_nothing_is_open()
    {
        var code = RepoSources.MainWindowCode();
        Assert.Contains("var hasMedia = !shell.StageEmpty;", code, StringComparison.Ordinal);
        Assert.Contains("new[] { PlayButton, StopButton, SkipBackButton, SkipForwardButton }", code, StringComparison.Ordinal);
        Assert.Contains("SeekSlider.IsEnabled = hasMedia;", code, StringComparison.Ordinal);
        var xaml = Read("src", "VideoPlayer.App", "MainWindow.xaml");
        foreach (var name in new[] { "StopButton", "SkipBackButton", "SkipForwardButton" })
        {
            Assert.Contains($"x:Name=\"{name}\"", xaml, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void The_slider_helper_buttons_are_left_out_of_the_accessibility_tree_instead_of_named()
    {
        var app = Read("src", "VideoPlayer.App", "App.xaml");
        Assert.DoesNotContain("값 늘리기", app, StringComparison.Ordinal);
        Assert.DoesNotContain("값 줄이기", app, StringComparison.Ordinal);
        Assert.DoesNotContain("<RepeatButton Command=\"Slider.", app, StringComparison.Ordinal);
        var peer = Read("src", "VideoPlayer.App", "SliderHelperButton.cs");
        Assert.Contains("IsControlElementCore() => false", peer, StringComparison.Ordinal);
        Assert.Contains("IsContentElementCore() => false", peer, StringComparison.Ordinal);
    }

    [Fact]
    public void Open_file_and_the_playlist_toggle_stay_in_the_controller_while_it_floats()
    {
        var xaml = Read("src", "VideoPlayer.App", "MainWindow.xaml");
        Assert.DoesNotMatch(new Regex("Tag=\"FullOnly\"[^>]*Click=\"OpenFile_Click\""), xaml);
        Assert.DoesNotMatch(new Regex("Tag=\"FullOnly\"[^>]*x:Name=\"SidebarToggle\""), xaml);
        var chrome = Read("src", "VideoPlayer.App", "MainWindow.FloatingChrome.cs");
        Assert.DoesNotContain("SidebarToggle.Visibility", chrome, StringComparison.Ordinal);
    }

    [Fact]
    public void The_quick_menu_and_the_view_menu_use_one_name_per_thing_and_do_not_repeat_rows_within_the_quick_menu()
    {
        var tiles = Read("src", "VideoPlayer.App", "QuickMenuPanel.xaml");
        foreach (var label in new[] { "파일 열기", "자막 언어", "자막 편집", "화면 비율", "화면 조정", "캡처", "환경설정" })
        {
            Assert.Contains($"<TextBlock Text=\"{label}\"", tiles, StringComparison.Ordinal);
        }

        foreach (var oldName in new[] { "파일열기", "자막언어", "자막편집", "화면비율", "화면조정", "화면캡처" })
        {
            Assert.DoesNotContain(oldName, tiles, StringComparison.Ordinal);
        }

        // The playlist is "재생목록" on the button, in the menu and in the shortcut table; "사이드바" is gone from the menu.
        var xaml = Read("src", "VideoPlayer.App", "MainWindow.xaml");
        Assert.Contains("Header=\"재생목록\"", xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("Header=\"사이드바\"", xaml, StringComparison.Ordinal);

        // 환경설정 holds playback settings only; fit and HDR live once, in 화면 조정.
        var quick = Read("src", "VideoPlayer.App", "MainWindow.QuickMenu.cs");
        var settings = quick[quick.IndexOf("private void ShowQuickSettingsMenu()", StringComparison.Ordinal)..];
        settings = settings[..settings.IndexOf("private void ShowQuickCaptureSheet()", StringComparison.Ordinal)];
        Assert.DoesNotContain("AddQuickFitChoices", settings, StringComparison.Ordinal);
        Assert.DoesNotContain("AddQuickHdrChoices", settings, StringComparison.Ordinal);
        Assert.Contains("\"Enter / F11\"", quick, StringComparison.Ordinal);
    }
}

// Answers: do the files that draw the interface stay inside the agreed type, icon and corner steps, and is every style in them still used?
public class DesignTokenTests
{
    private static readonly string[] Files = ["App.xaml", "MainWindow.xaml", "QuickMenuPanel.xaml", "SeriesPage.xaml", "OpenUrlDialog.xaml", "ShortcutsDialog.xaml", "ConfirmDialog.xaml",
        "Sheets/YouTubeListSheet.xaml", "Sheets/YouTubeSheetTheme.xaml"];

    private static IEnumerable<string> Sources()
        => Files.Select(file => RepoSources.Read(Path.Combine("src", "VideoPlayer.App", file)));

    [Fact]
    public void Font_sizes_use_four_steps_and_one_face()
    {
        var sizes = Sources()
            .SelectMany(text => Regex.Matches(text, "(?:FontSize=\"|Property=\"FontSize\" Value=\")([0-9.]+)\"").Select(match => match.Groups[1].Value))
            .Distinct()
            .OrderBy(double.Parse)
            .ToList();
        Assert.Equal(["11", "13", "16", "20"], sizes);

        foreach (var text in Sources())
        {
            Assert.DoesNotMatch(new Regex("(?:FontFamily=\"|Property=\"FontFamily\" Value=\")Segoe UI\""), text);
        }

        var app = RepoSources.Read(Path.Combine("src", "VideoPlayer.App", "App.xaml"));
        Assert.Single(Regex.Matches(app, "<FontFamily x:Key="));
        Assert.Contains("<FontFamily x:Key=\"UiFont\">Segoe UI</FontFamily>", app, StringComparison.Ordinal);
    }

    [Fact]
    public void Icon_sizes_use_three_steps_and_the_start_tiles_use_the_large_one()
    {
        var sizes = Sources()
            .SelectMany(text => Regex.Matches(text, "<local:MaterialIcon[^>]*?Width=\"([0-9]+)\"").Select(match => match.Groups[1].Value))
            .Distinct()
            .OrderBy(int.Parse)
            .ToList();
        Assert.Equal(["12", "16", "20", "32"], sizes);
    }

    // A dark panel melts into a dark picture. 이동 간격, the dialogs and the menus had a line around them, the other panels had none.
    [Theory]
    [InlineData("CaptureBanner")]
    [InlineData("ClipBanner")]
    [InlineData("CaptureSheet")]
    [InlineData("SubtitleSheet")]
    [InlineData("JumpSecondsSheet")]
    [InlineData("ClipSheet")]
    [InlineData("SidebarPanel")]
    public void Every_panel_over_the_picture_has_the_same_edge(string name)
        => Assert.Matches(
            new Regex($"<Border x:Name=\"{name}\"[^>]*BorderBrush=\"\\{{StaticResource (SkinABorderBrush|JumpSheetBorderBrush)\\}}\" BorderThickness=\"1\""),
            RepoSources.Read(Path.Combine("src", "VideoPlayer.App", "MainWindow.xaml")));

    [Fact]
    public void Corner_radii_use_two_steps_besides_square()
    {
        var radii = Sources()
            .SelectMany(text => Regex.Matches(text, "(?:CornerRadius=\"|Property=\"CornerRadius\" Value=\")([0-9]+)\"").Select(match => match.Groups[1].Value))
            .Distinct()
            .OrderBy(int.Parse)
            .ToList();
        Assert.Equal(["0", "4", "8"], radii);
    }

    [Fact]
    public void No_colour_style_or_icon_is_kept_that_nothing_uses()
    {
        var folder = RepoSources.AppDirectory();
        var texts = Directory.EnumerateFiles(folder, "*.*", SearchOption.AllDirectories)
            .Where(path => Path.GetExtension(path) is ".xaml" or ".cs" && !Path.GetRelativePath(folder, path).StartsWith("obj", StringComparison.Ordinal))
            .ToDictionary(path => path, File.ReadAllText);
        var all = string.Join('\n', texts.Values);
        var unused = texts.Where(file => file.Key.EndsWith(".xaml", StringComparison.Ordinal))
            .SelectMany(file => Regex.Matches(file.Value, "x:Key=\"([^\"{]+)\"").Select(match => match.Groups[1].Value))
            .Where(key => Regex.Count(all, $@"(?<![\w.]){Regex.Escape(key)}(?![\w.])") < 2);
        Assert.Empty(unused);
    }

    [Fact]
    public void A_button_that_answers_the_pointer_answers_the_press_too()
    {
        var templates = Sources()
            .SelectMany(text => Regex.Matches(text, "<ControlTemplate [^>]*TargetType=\"Button\">.*?</ControlTemplate>", RegexOptions.Singleline).Select(match => match.Value))
            .Where(template => template.Contains("\"IsMouseOver\"", StringComparison.Ordinal))
            .ToList();
        Assert.NotEmpty(templates);
        Assert.All(templates, template => Assert.Contains("\"IsPressed\"", template, StringComparison.Ordinal));
    }

    [Fact]
    public void Lines_stay_sharp_between_the_scales_of_windows_and_a_long_tooltip_wraps()
    {
        Assert.All(Sources().Where(text => text.StartsWith("<Window", StringComparison.Ordinal)),
            window => Assert.Contains("UseLayoutRounding=\"True\"", window, StringComparison.Ordinal));

        var app = RepoSources.Read(Path.Combine("src", "VideoPlayer.App", "App.xaml"));
        foreach (var popup in new[] { "ContextMenu", "ToolTip" })
        {
            var style = app[app.IndexOf($"<Style TargetType=\"{popup}\">", StringComparison.Ordinal)..];
            style = style[..style.IndexOf("\n    </Style>", StringComparison.Ordinal)];
            Assert.Contains("<Setter Property=\"UseLayoutRounding\" Value=\"True\"/>", style, StringComparison.Ordinal);
            if (popup == "ToolTip")
            {
                Assert.Contains("<Setter Property=\"MaxWidth\" Value=\"420\"/>", style, StringComparison.Ordinal);
                Assert.Contains("<Setter Property=\"TextWrapping\" Value=\"Wrap\"/>", style, StringComparison.Ordinal);
            }
        }
    }

    [Fact]
    public void Both_banners_are_red_when_something_failed()
    {
        var code = RepoSources.MainWindowCode();
        Assert.Contains("ClipBanner.Background = Tokens.Brush(banner.Kind == ClipBannerKind.Failure ? \"SkinADangerOverlayBrush\" : \"SkinAOverlayBrush\");", code, StringComparison.Ordinal);
        Assert.Matches(new Regex("CaptureBanner\\.Background = banner\\.Kind == CaptureBannerKind\\.Failure\\s*\\? Tokens\\.Brush\\(\"SkinADangerOverlayBrush\"\\)"), code);
    }
}
