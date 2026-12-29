using System.Text.RegularExpressions;

namespace VideoPlayer.Tests;

// Answers: are the names and state hooks present in the markup and code? The smoke project walks the live tree for the same rule;
// whether a screen reader speaks them well is not answered here.
public class AccessibleNameTests
{
    [Fact]
    public void Sliders_and_icon_buttons_in_the_main_window_carry_a_name()
    {
        var xaml = Read(Path.Combine("src", "VideoPlayer.App", "MainWindow.xaml"));
        foreach (var expected in new[]
        {
            "x:Name=\"SeekSlider\" Minimum=\"0\" Maximum=\"1\" Value=\"0\" Height=\"16\" AutomationProperties.Name=\"재생 위치\"",
            "x:Name=\"VolumeSlider\" Grid.Column=\"1\" Minimum=\"0\" Maximum=\"1\" Value=\"1\" AutomationProperties.Name=\"음량\"",
            "x:Name=\"QuickMenuButton\" Click=\"QuickMenuButton_Click\" AutomationProperties.Name=\"퀵메뉴\"",
            "AutomationProperties.Name=\"되감기\"",
            "AutomationProperties.Name=\"정지\"",
            "AutomationProperties.Name=\"빨리감기\"",
            "x:Name=\"SidebarList\" AutomationProperties.Name=\"재생목록\""
        })
        {
            Assert.Contains(expected, xaml, StringComparison.Ordinal);
        }

        Assert.Contains("AutomationProperties.Name=\"파일 주소 또는 유튜브 링크\"", Read(Path.Combine("src", "VideoPlayer.App", "OpenUrlDialog.xaml")), StringComparison.Ordinal);
    }

    [Fact]
    public void Slider_repeat_buttons_are_never_tab_stops_and_stay_out_of_the_accessibility_tree()
    {
        var app = Read(Path.Combine("src", "VideoPlayer.App", "App.xaml"));
        var repeats = Regex.Matches(app, "<local:SliderHelperButton Command=\"Slider\\.(Decrease|Increase)Large\"[^>]*>").Select(match => match.Value).ToList();
        // One on each side of the thumb, for the seek bar and for the volume.
        Assert.Equal(4, repeats.Count);
        foreach (var repeat in repeats)
        {
            Assert.Contains("Focusable=\"False\"", repeat, StringComparison.Ordinal);
            Assert.Contains("IsTabStop=\"False\"", repeat, StringComparison.Ordinal);
            Assert.DoesNotContain("AutomationProperties.Name=", repeat, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Toggle_like_buttons_expose_their_state_through_item_status()
    {
        var main = Read(Path.Combine("src", "VideoPlayer.App", "MainWindow.xaml.cs"));
        var clip = Read(Path.Combine("src", "VideoPlayer.App", "MainWindow.Clip.cs"));
        Assert.Contains("SetItemStatus(SidebarToggle, open ? \"열림\" : \"닫힘\")", main, StringComparison.Ordinal);
        Assert.Contains("SetItemStatus(VolumeButton, volume.Muted ? \"음소거됨\" : \"소리 켜짐\")", main, StringComparison.Ordinal);
        Assert.Contains("SetItemStatus(LoopPlaybackButton, _session.PlaybackLoopOn ? \"켜짐\" : \"꺼짐\")", clip, StringComparison.Ordinal);
        Assert.Contains("SetItemStatus(\n            RangeStartButton", clip.Replace("\r\n", "\n"), StringComparison.Ordinal);
        Assert.Contains("SetItemStatus(\n            RangeEndButton", clip.Replace("\r\n", "\n"), StringComparison.Ordinal);
    }

    private static string Read(string relative)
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
