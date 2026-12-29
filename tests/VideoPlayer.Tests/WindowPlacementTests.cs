using System.Xml.Linq;
using VideoPlayer.Core.Library;

namespace VideoPlayer.Tests;

// Answers: on every common screen and scale, does the window open whole in the part of the screen the taskbar leaves free, so that the
// control bar and the close button can be reached? The numbers are WPF units: pixels divided by the scale, with the 48 units of a
// Windows 11 taskbar taken off the height. What the real window does on a real screen is checked by the picture tour.
public class WindowPlacementTests
{
    public static TheoryData<double, double> FreeParts => new()
    {
        { 1920, 1032 },                      // 1920x1080 at 100 %
        { 1920 / 1.25, (1080 / 1.25) - 48 }, // 1536x816
        { 1920 / 1.5, (1080 / 1.5) - 48 },   // 1280x672
        { 1920 / 1.75, (1080 / 1.75) - 48 }, // 1097x569, lower than the window's old minimum of 600
        { 1366, 720 }                        // 1366x768 at 100 %
    };

    [Theory]
    [MemberData(nameof(FreeParts))]
    public void The_first_window_is_as_large_as_the_screen_allows_and_in_its_middle(double width, double height)
    {
        var work = new WindowBounds(0, 0, width, height);

        var first = WindowBounds.FirstStart(work);

        Assert.Equal(Math.Min(1280, width), first.Width);
        Assert.Equal(Math.Min(800, height), first.Height);
        Assert.Equal((width - first.Width) / 2, first.X, 6);
        Assert.Equal((height - first.Height) / 2, first.Y, 6);
        AssertInside(work, first);
    }

    [Theory]
    [MemberData(nameof(FreeParts))]
    public void A_window_from_another_screen_or_scale_is_made_to_fit_and_shown_whole(double width, double height)
    {
        var work = new WindowBounds(0, 0, width, height);
        foreach (var remembered in new[] { WindowBounds.Default, new WindowBounds(900, 500, 1600, 900), new WindowBounds(-300, -10, 1000, 560) })
        {
            var opened = remembered.FitTo(work, sameScreen: false);

            AssertInside(work, opened);
            Assert.Equal(Math.Min(remembered.Width, width), opened.Width);
            Assert.Equal(Math.Min(remembered.Height, height), opened.Height);
        }
    }

    [Fact]
    public void A_window_left_half_outside_the_same_screen_stays_there_unless_it_is_too_large()
    {
        var work = new WindowBounds(0, 0, 1536, 816);
        var half = new WindowBounds(900, 500, 1280, 800);
        Assert.Equal(half, half.FitTo(work, sameScreen: true));

        Assert.Equal(work, new WindowBounds(-40, -20, 1700, 900).FitTo(work, sameScreen: true));
        AssertInside(work, new WindowBounds(900, 500, 1280, 900).FitTo(work, sameScreen: true));
    }

    [Fact]
    public void A_screen_left_of_the_main_one_has_its_own_place()
    {
        var work = new WindowBounds(-1920, 200, 1920, 1032);
        AssertInside(work, WindowBounds.FirstStart(work));
        AssertInside(work, new WindowBounds(-2400, 900, 1280, 800).FitTo(work, sameScreen: false));
    }

    [Fact]
    public void The_height_a_cinema_video_took_is_given_back_above_the_taskbar()
    {
        var work = new WindowBounds(0, 0, 1536, 816);
        var cinema = new WindowBounds(0, 85, 1536, 645);

        var next = cinema.WithHeight(800, work);

        Assert.Equal(800, next.Height);
        AssertInside(work, next);
        var half = new WindowBounds(900, 500, 1280, 800);
        Assert.Equal(half, half.WithHeight(800, work));
    }

    [Fact]
    public void The_free_part_is_kept_with_the_window_and_an_older_file_counts_as_another_screen()
    {
        var memory = new WindowMemory { WorkArea = new WindowBounds(0, 0, 1920 / 1.75, (1080 / 1.75) - 48) };
        memory.Remember(new WindowBounds(10, 20, 1000, 560));

        var read = WindowMemory.FromJson(memory.ToJson());

        Assert.Equal(memory.WorkArea, read.WorkArea);
        Assert.Equal(memory.Bounds, read.Bounds);
        Assert.Null(WindowMemory.FromJson("{\"bounds\":{\"x\":80,\"y\":80,\"width\":1280,\"height\":800},\"fitMode\":\"contain\"}").WorkArea);
    }

    [Fact]
    public void The_window_asks_for_the_free_part_before_it_is_shown_and_its_minimum_follows_it()
    {
        var main = RepoSources.Read("src/VideoPlayer.App/MainWindow.xaml.cs");
        var apply = main[main.IndexOf("private void ApplyWindowMemory(", StringComparison.Ordinal)..];
        apply = apply[..apply.IndexOf("private void ApplySidebar(", StringComparison.Ordinal)];
        Assert.Contains("SourceInitialized +=", apply, StringComparison.Ordinal);
        Assert.Contains("work == memory.WorkArea", apply, StringComparison.Ordinal);
        // The old minimum would win over a smaller size that is set first.
        var limit = apply.IndexOf("LimitMinimumSize(work);", StringComparison.Ordinal);
        Assert.True(limit > 0 && limit < apply.IndexOf("WindowBounds.FirstStart(work)", StringComparison.Ordinal));

        var fit = RepoSources.Read("src/VideoPlayer.App/MainWindow.VideoFit.cs");
        Assert.Contains("MinWidth = Math.Min(work.Width,", fit, StringComparison.Ordinal);
        Assert.Contains("MinHeight = Math.Min(work.Height,", fit, StringComparison.Ordinal);

        var closing = main[main.IndexOf("private void OnClosing(", StringComparison.Ordinal)..];
        Assert.True(closing.IndexOf("_session.Window.WorkArea = work;", StringComparison.Ordinal) < closing.IndexOf("_session.RememberWindow(", StringComparison.Ordinal));
    }

    [Fact]
    public void A_window_closed_narrow_over_an_upright_video_opens_whole_at_the_size_of_the_empty_player()
    {
        var work = new WindowBounds(0, 0, 1920, 1032);
        var upright = new WindowBounds(1450, 100, 460, 800);
        var opened = upright.FitTo(work, sameScreen: true, minWidth: 960, minHeight: 540);
        Assert.Equal((960d, 800d), (opened.Width, opened.Height));
        AssertInside(work, opened);
        Assert.Equal(upright, upright.FitTo(work, sameScreen: true, minWidth: 400, minHeight: 300));
        Assert.Contains("FitTo(work, work == memory.WorkArea, MinWidth, MinHeight)", RepoSources.Read("src/VideoPlayer.App/MainWindow.xaml.cs"), StringComparison.Ordinal);
    }

    [Fact]
    public void The_shortcut_list_and_the_youtube_sheet_end_at_the_taskbar_and_scroll_inside()
    {
        var main = RepoSources.Read("src/VideoPlayer.App/MainWindow.xaml.cs");
        Assert.Contains("new ShortcutsDialog { Owner = this, MaxHeight = WorkArea().Height }", main, StringComparison.Ordinal);
        Assert.Contains("YtDlpLocator.ResolveFromEnvironment()) { Owner = this, MaxHeight = WorkArea().Height }", main, StringComparison.Ordinal);

        // The rows scroll, the buttons do not scroll away with them.
        foreach (var (file, list, button) in new[] { ("ShortcutsDialog.xaml", "ShortcutList", "CloseButton"), ("Sheets/YouTubeListSheet.xaml", "ItemList", "CloseFooterButton") })
        {
            var xaml = XDocument.Parse(RepoSources.Read("src/VideoPlayer.App/" + file));
            Assert.Contains(Named(xaml, list).Ancestors(), static parent => parent.Name.LocalName == "ScrollViewer");
            Assert.DoesNotContain(Named(xaml, button).Ancestors(), static parent => parent.Name.LocalName == "ScrollViewer");
        }

        // Nothing in the list takes the focus, so the keys are passed on to it.
        var dialog = RepoSources.Read("src/VideoPlayer.App/ShortcutsDialog.xaml.cs");
        Assert.Contains("ShortcutScroll.PageDown();", dialog, StringComparison.Ordinal);
        Assert.Contains("ShortcutScroll.ScrollToEnd();", dialog, StringComparison.Ordinal);
    }

    private static XElement Named(XDocument xaml, string name)
        => Assert.Single(xaml.Descendants(), element => element.Attributes().Any(attribute => attribute.Name.LocalName == "Name" && attribute.Value == name));

    private static void AssertInside(WindowBounds area, WindowBounds window)
    {
        const double rounding = 0.001;
        Assert.InRange(window.X, area.X - rounding, area.X + area.Width - window.Width + rounding);
        Assert.InRange(window.Y, area.Y - rounding, area.Y + area.Height - window.Height + rounding);
    }
}
