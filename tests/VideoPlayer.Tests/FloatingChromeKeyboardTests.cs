namespace VideoPlayer.Tests;

// Answers: can a keyboard user reach the floating controller and caption pill? They are popup windows and Tab never crosses
// into a popup window by itself, so with a video open the controller's buttons were out of reach (P5, e5, found it). The
// behaviour is checked on the running app (Tab, auto-hide, Esc); these pin the wiring.
public class FloatingChromeKeyboardTests
{
    [Fact]
    public void Tab_in_the_window_is_taken_into_the_floating_chrome_and_Esc_brings_focus_back()
    {
        var code = RepoSources.MainWindowCode();
        var handler = code.IndexOf("private void OnPreviewKeyDown", StringComparison.Ordinal);
        Assert.True(handler > 0);
        var start = code[handler..code.IndexOf("switch (e.Key)", handler, StringComparison.Ordinal)];
        Assert.Contains("TabThroughFloatingChrome(Keyboard.Modifiers == ModifierKeys.Shift)", start, StringComparison.Ordinal);
        Assert.Contains("e.Key == Key.Escape && FloatingChromeHasKeyboardFocus()", start, StringComparison.Ordinal);
        // A sheet opened from the menu leaves focus on the controller button that opened it; Esc must still close the sheet.
        Assert.Contains("FloatingChromeHasKeyboardFocus() && !AnySheetOpen()", start, StringComparison.Ordinal);
        // A sheet in its own popup is entered first, as before.
        Assert.True(start.IndexOf("EnterOverlayWithTab", StringComparison.Ordinal) < start.IndexOf("TabThroughFloatingChrome", StringComparison.Ordinal));
    }

    [Fact]
    public void The_controller_stays_on_screen_while_keyboard_focus_is_inside_it()
    {
        var chrome = RepoSources.Read(Path.Combine("src", "VideoPlayer.App", "MainWindow.FloatingChrome.cs"));
        Assert.Contains("var show = !overPicture || shell.ChromeVisible || FloatingChromeHasKeyboardFocus() || SharedMenusAreOpen;", chrome, StringComparison.Ordinal);
    }

    [Fact]
    public void A_hidden_controller_is_woken_by_the_first_Tab_and_the_stops_run_top_to_bottom()
    {
        var chrome = RepoSources.Read(Path.Combine("src", "VideoPlayer.App", "MainWindow.FloatingChrome.cs"));
        var at = chrome.IndexOf("private bool TabThroughFloatingChrome", StringComparison.Ordinal);
        Assert.True(at > 0);
        var body = chrome[at..];
        Assert.Contains("_session.UpdateChromeVisibility(", body, StringComparison.Ordinal);
        Assert.Contains("retry: false", body, StringComparison.Ordinal);
        // Caption pill (title, window buttons) before the controller, as on screen.
        var stops = chrome[chrome.IndexOf("FloatingChromeStops()", StringComparison.Ordinal)..];
        Assert.True(stops.IndexOf("CaptionBar", StringComparison.Ordinal) < stops.IndexOf("TransportBar", StringComparison.Ordinal));
    }
}
