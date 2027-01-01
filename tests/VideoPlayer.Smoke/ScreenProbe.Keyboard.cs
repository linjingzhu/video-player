using System.Collections.Concurrent;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using VideoPlayer.Core.Shell;
using Controls = System.Windows.Controls;
using Keyboard = System.Windows.Input.Keyboard;

namespace VideoPlayer.Smoke;

// The player for somebody who has no mouse, does not see the screen or has little room on it. The keys are real key presses.
internal static partial class ScreenProbe
{
    // The very first window: as much of 1280x720 as there is room for above the taskbar, in the middle.
    private static void FirstWindow()
    {
        var work = System.Windows.SystemParameters.WorkArea;
        var width = Math.Min(1280, work.Width);
        var height = Math.Min(720, work.Height);
        var wanted = new System.Windows.Rect(work.X + ((work.Width - width) / 2), work.Y + ((work.Height - height) / 2), width, height);
        var got = new System.Windows.Rect(_window.Left, _window.Top, _window.ActualWidth, _window.ActualHeight);
        if (Math.Abs(got.X - wanted.X) > 1 || Math.Abs(got.Y - wanted.Y) > 1 || Math.Abs(got.Width - wanted.Width) > 1 || Math.Abs(got.Height - wanted.Height) > 1)
        {
            Problems.Add($"the first window is at {got}, not at {wanted}");
        }
    }

    // Esc stops the countdown to the next title, and Tab reaches the buttons that lie over the picture in windows of their own.
    private static async Task KeyboardOnly(string first)
    {
        await Countdown(first);
        await Shot("48-countdown", 200);
        Key(0x1B);
        await Wait(400);
        if (_session.Shell.NextEpisode.AutoNextPending || !_session.AutoNextOffer.Cancelled)
        {
            Problems.Add("Esc does not cancel the countdown to the next title");
        }

        Call("FocusStage");
        await TabTo("NextCtaButton", 1);
        Click("Snapshot_Click");
        await Wait(900);
        await TabTo("CaptureBannerFolderButton", 1);
        await Shot("48-tab-to-folder", 200);
        Set("_captureBannerSince", DateTimeOffset.UtcNow.AddMinutes(-1));
        await Wait(600);
        if (!Find("CaptureBanner").IsVisible)
        {
            Problems.Add("a notice leaves while the keyboard is on its button");
        }

        Key(0x1B);
        await Wait(600);
        if (!_window.IsKeyboardFocused || Find("CaptureBanner").IsVisible)
        {
            Problems.Add($"after Esc on 폴더 열기 the keyboard is on {Keyboard.FocusedElement} and the notice is {(Find("CaptureBanner").IsVisible ? "still there" : "gone")}");
        }

        if (Path.GetFileName(_session.Current?.Path) != Path.GetFileName(first))
        {
            Problems.Add("the next title opened although its countdown was cancelled");
        }
    }

    // Opened with the keyboard, from its button or from the menu, the playlist has the keyboard.
    private static async Task PlaylistByKeyboard()
    {
        Find("SidebarToggle").Focus();
        Key(0x20);
        await Opened("its button");
        await Shot("49-playlist-by-keyboard", 100);
        Key(0x1B);
        await Wait(300);

        Call("OpenStageMenuFromKeyboard");
        await Wait(400);
        ((Controls.Button)Find("QuickMenuButton")).ContextMenu!.Items.OfType<Controls.MenuItem>().Single(static row => Equals(row.Tag, "sidebar")).Focus();
        Key(0x0D);
        await Opened("the menu");
        Key(0x1B);
        await Wait(300);
        if (_session.Shell.Sidebar.Open || !_window.IsKeyboardFocused)
        {
            Problems.Add($"Esc in the playlist does not go back to the player: the keyboard is on {Keyboard.FocusedElement}");
        }

        static async Task Opened(string way)
        {
            await Wait(700);
            if (!Find("SidebarList").IsKeyboardFocusWithin)
            {
                Problems.Add($"the playlist opened from {way} does not get the keyboard, which is on {Keyboard.FocusedElement}");
            }
        }
    }

    // A message or another program closes the popups. Afterwards the keyboard is where it was, in the playlist or in a sheet. Up and down go
    // through the rows of a sheet and leave the volume alone, and M held down is one press.
    private static async Task KeyboardComesBack()
    {
        Call("OpenSidebarWithFocus");
        await Wait(700);
        var row = Keyboard.FocusedElement;
        await AnotherWindow();
        Expect(row == Keyboard.FocusedElement, $"after another window the keyboard is on {Keyboard.FocusedElement}, not on the playlist row {row}");
        Key(0x1B);
        await Wait(300);
        Expect(!_session.Shell.Sidebar.Open, "Esc does not close the playlist after another window");

        Click("CaptureMenu_Click");
        await Wait(500);
        Key(0x09);
        await Wait(200);
        var level = _session.Engine.Volume;
        var first = Keyboard.FocusedElement;
        await AnotherWindow();
        var back = Keyboard.FocusedElement;
        Key(0x28);
        await Wait(200);
        var down = Keyboard.FocusedElement;
        await Shot("49-sheet-by-keyboard", 100);
        Key(0x26);
        await Wait(200);
        Expect(Find("CaptureSheet").IsKeyboardFocusWithin && back == first && down != first && Keyboard.FocusedElement == first && _session.Engine.Volume == level,
            $"in the capture sheet the keyboard started on {first}, was on {back} after another window, on {down} after Down and on {Keyboard.FocusedElement} after Up; the volume went from {level} to {_session.Engine.Volume}");
        Key(0x1B);
        await Wait(300);

        Call("FocusStage");
        var muted = _session.Shell.Volume.Muted;
        for (var i = 0; i < 4; i++)
        {
            Native.keybd_event(0x4D, 0, 0, 0);
            await Wait(60);
        }

        Native.keybd_event(0x4D, 0, 2, 0);
        await Wait(200);
        Expect(_session.Shell.Volume.Muted != muted, "M held down for a moment switched the sound more than once");
        Key(0x4D);
        await Wait(200);

        static async Task AnotherWindow()
        {
            var other = new System.Windows.Window { Owner = _window, Width = 320, Height = 200 };
            other.Show();
            await Wait(500);
            other.Close();
            await Wait(600);
        }
    }

    // In fullscreen Esc also leaves: the countdown comes first, then the bar that has the keyboard, and Tab goes through both.
    private static async Task FullscreenByKeyboard(string first)
    {
        Click("Fullscreen_Click");
        await Countdown(first);
        Call("FocusStage");
        await TabTo("CancelAutoNextButton", 2);
        await Shot("49-fullscreen-countdown", 200);
        Key(0x09);
        await Wait(200);
        if (!Find("TransportBar").IsKeyboardFocusWithin)
        {
            Problems.Add($"in fullscreen Tab does not go on from 취소 to the bar: the keyboard is on {Keyboard.FocusedElement}");
        }

        // Held down it is still one press.
        for (var i = 0; i < 4; i++)
        {
            Native.keybd_event(0x1B, 0, 0, 0);
            await Wait(120);
        }

        Native.keybd_event(0x1B, 0, 2, 0);
        await Wait(300);
        if (_session.Shell.NextEpisode.AutoNextPending || _session.Shell.Screen != ShellScreen.Fullscreen)
        {
            Problems.Add("Esc in fullscreen does not cancel only the countdown");
        }

        Key(0x1B);
        await Wait(300);
        Expect(_window.IsKeyboardFocused && _session.Shell.Screen == ShellScreen.Fullscreen,
            $"the second Esc in fullscreen: {_session.Shell.Screen}, the keyboard on {KeyboardAt()}");
        Key(0x1B);
        await Wait(500);
        if (_session.Shell.Screen == ShellScreen.Fullscreen)
        {
            Problems.Add("the third Esc does not leave fullscreen");
            Click("Fullscreen_Click");
        }
    }

    // What was said while another app was in front is still there when the person comes back.
    private static async Task NoticeBehindAnotherWindow()
    {
        Key(0x49);
        await Wait(500);
        var other = new System.Windows.Window { Owner = _window, Width = 320, Height = 200 };
        other.Show();
        await Wait(300);
        Set("_clipBannerSince", DateTimeOffset.UtcNow.AddMinutes(-1));
        await Wait(600);
        other.Close();
        await Wait(600);
        if (!Find("ClipBanner").IsVisible)
        {
            Problems.Add("a notice is gone after another window was in front of the player");
        }

        Set("_clipBannerSince", DateTimeOffset.UtcNow.AddMinutes(-1));
        await Wait(600);
        if (Find("ClipBanner").IsVisible)
        {
            Problems.Add("a notice stays after its time");
        }

        _session.ClearRange();
    }

    // Listens the way a screen reader does: a notice is said once, a held key once, and the place in the video only after it was set.
    private static async Task ScreenReader()
    {
        var heard = new ConcurrentQueue<string>();
        var times = 0;
        var listening = Task.Run(() =>
        {
            Automation.AddAutomationEventHandler(AutomationElementIdentifiers.LiveRegionChangedEvent, AutomationElement.RootElement, TreeScope.Subtree,
                (line, _) => Hear(line, static element => element.Current.Name));
            // As NVDA does it, the gauge is asked for its value; the one inside the event can be empty. A gauge without a text has only its number.
            Automation.AddAutomationPropertyChangedEventHandler(AutomationElement.RootElement, TreeScope.Subtree,
                (gauge, change) => Hear(gauge, element => "value " + (element.TryGetCurrentPattern(ValuePattern.Pattern, out var text)
                    ? ((ValuePattern)text).Current.Value : change.NewValue)),
                ValuePattern.ValueProperty, RangeValuePattern.ValueProperty);
        });
        if (await Task.WhenAny(listening, Wait(10_000)) != listening)
        {
            Problems.Add("Windows did not let the tour listen like a screen reader");
            return;
        }

        await listening;
        var level = _session.Engine.Volume;
        try
        {
            Click("Snapshot_Click");
            await Wait(1800);
            var notice = _session.Shell.CaptureBanner.Text;
            var afterScreenshot = Heard();

            // Windows hands every event to a listener twice, and to one in a process of its own as well. Two events on purpose are the measure.
            var banner = UIElementAutomationPeer.CreatePeerForElement(Find("CaptureBannerText"));
            banner.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
            banner.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
            await Wait(700);
            times = Heard().Length / 2;
            Console.WriteLine($"         one event is heard {times} times");
            if (times == 0)
            {
                Problems.Add("the tour does not hear the events it raises itself");
                return;
            }

            Expect("after a screenshot", afterScreenshot, notice);

            Click("JumpSecondsMenu_Click");
            await Wait(1200);
            Expect("when a sheet opens", Heard(), $"이동 간격(초). {UiCopy.SheetEntry}");
            Key(0x1B);
            await Wait(300);
            Heard();

            Call("FocusStage");
            for (var i = 0; i < 5; i++)
            {
                Key(0x28);
                await Wait(60);
            }

            var volume = _session.Shell.OverlaySkip;
            await Wait(900);
            Expect("after a held volume key", Heard(), volume);

            Find("VolumeSlider").Focus();
            Key(0x28);
            await Wait(100);
            volume = _session.Shell.OverlaySkip;
            await Wait(1200);
            Expect("after a key on the volume gauge", Heard(), volume);

            // An earlier step cancelled the countdown of this title, which holds until another one is opened.
            _session.AutoNextOffer.ResetForNewTitle();
            _session.SeekAbsolute(_session.Engine.Duration - 0.6);
            if (_session.Shell.IsPaused)
            {
                Click("PlayButton");
            }

            for (var i = 0; i < 40 && !_session.Shell.NextEpisode.AutoNextPending; i++)
            {
                await Wait(100);
            }

            await Wait(1600);
            Expect("when the countdown to the next title starts", Heard(), UiCopy.NextEpisodeSoon);
            Key(0x1B);
            await Wait(300);
            Heard();

            _session.SeekAbsolute(8);
            Click("PlayButton");
            await Wait(1800);
            Expect("while the video plays", Heard());

            Click("PlayButton");
            Find("SeekSlider").Focus();
            Key(0x24);
            await Wait(1500);
            Expect("after Home on the seek bar", Heard(), "value " + AutomationProperties.GetItemStatus(Find("SeekSlider")));
        }
        finally
        {
            _session.SetVolume(level);
            await Task.WhenAny(Task.Run(Automation.RemoveAllEventHandlers), Wait(5_000));
        }

        void Hear(object sender, Func<AutomationElement, string> words)
        {
            // A line that left the screen while its words were asked for throws; WPF drops that.
            if (sender is AutomationElement element && element.Current.ProcessId == Environment.ProcessId)
            {
                heard.Enqueue(words(element));
            }
        }

        string[] Heard()
        {
            var lines = heard.ToArray();
            heard.Clear();
            return lines;
        }

        void Expect(string when, string[] got, params string[] wanted)
        {
            Console.WriteLine($"         {when}: {string.Join(" | ", got)}");
            if (!got.SequenceEqual(wanted.SelectMany(line => Enumerable.Repeat(line, times))))
            {
                Problems.Add($"{when} a screen reader hears '{string.Join(" | ", got)}' instead of {times} times '{string.Join(" | ", wanted)}'");
            }
        }
    }

    /// <summary>
    /// The pointer rests on 재생 with its tooltip up, another window comes to the front and goes again, as with Alt+Tab. The controller is in a new
    /// window then. WPF still measured against the old one: each movement of the mouse failed, and the player hung. What failed is told by Run.
    /// </summary>
    private static async Task ToolTipOfAClosedBar()
    {
        await PointerOn(Find("PlayButton"));
        await Wait(1000);
        var up = ToolTipIsUp();
        var other = Other();
        await Wait(500);
        var left = ToolTipIsUp();
        other.Close();
        await Wait(500);
        await PointerOn(Find("PlayButton"), 0.7);

        // The same before the tooltip had its time: it must not come up for a button that is gone.
        await Pointer(0.5, 0.5);
        var play = Find("PlayButton");
        var at = play.PointToScreen(new System.Windows.Point(play.ActualWidth / 2, play.ActualHeight / 2));
        Native.SetCursorPos((int)at.X, (int)at.Y);
        await Wait(200);
        other = Other();
        await Wait(1500);
        var late = ToolTipIsUp();
        other.Close();
        await Wait(500);
        await PointerOn(Find("PlayButton"), 0.7);
        if (!up || left || late)
        {
            Problems.Add($"the tooltip of 재생: up after a rest {up}, still up with the controller gone {left}, comes up when it is gone {late}");
        }

        static System.Windows.Window Other()
        {
            var window = new System.Windows.Window { Owner = _window, Left = _window.Left + 40, Top = _window.Top + 80, Width = 320, Height = 200 };
            window.Show();
            return window;
        }
    }

    private static bool ToolTipIsUp()
    {
        return System.Windows.PresentationSource.CurrentSources.OfType<System.Windows.Interop.HwndSource>().Any(source => source.RootVisual is { } root && Has(root));

        static bool Has(System.Windows.DependencyObject at)
            => at is Controls.ToolTip { IsOpen: true }
               || Enumerable.Range(0, System.Windows.Media.VisualTreeHelper.GetChildrenCount(at)).Any(i => Has(System.Windows.Media.VisualTreeHelper.GetChild(at, i)));
    }

    // On a Korean PC the keyboard mostly stands on 한글. A letter then goes to the input method first, and WPF calls its key ImeProcessed. The PC of
    // the tour has no Korean keyboard, so the event gets that name by hand, the way WPF gives it.
    private static async Task LetterInKoreanMode()
    {
        var before = _session.Shell.Volume.Muted;
        for (var press = 1; press <= 2; press++)
        {
            var key = new System.Windows.Input.KeyEventArgs(Keyboard.PrimaryDevice, System.Windows.PresentationSource.FromVisual(_window)!, Environment.TickCount, System.Windows.Input.Key.M)
            {
                RoutedEvent = Keyboard.PreviewKeyDownEvent
            };
            typeof(System.Windows.Input.KeyEventArgs).GetMethod("MarkImeProcessed", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(key, null);
            _window.RaiseEvent(key);
            await Wait(300);
            if (key.Key != System.Windows.Input.Key.ImeProcessed || !key.Handled || _session.Shell.Volume.Muted != (press == 1 ? !before : before))
            {
                Problems.Add($"M in Korean typing mode, press {press}: {key.Key}, handled {key.Handled}, sound off {_session.Shell.Volume.Muted}, at first {before}");
            }
        }
    }

    private static bool _errorsWanted;

    // WPF forgets a timer whose tick failed. With one thing missing from the window its ticks fail; once it is back the time on the bar has to go on.
    private static async Task ClockAfterAnError()
    {
        var title = _window.GetType().GetField("CaptionTitle", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var kept = title.GetValue(_window);
        _errorsWanted = true;
        title.SetValue(_window, null);
        await Wait(700);
        title.SetValue(_window, kept);
        await Wait(300);
        _errorsWanted = false;

        _session.SeekAbsolute(3);
        if (_session.Shell.IsPaused)
        {
            _session.PlayPause();
        }

        await Wait(500);
        var time = (Controls.TextBlock)Find("OverlayTime");
        var before = time.Text;
        await Wait(2200);
        if (time.Text == before)
        {
            Problems.Add($"after an error the window stands still at {before}, the video is at {_session.Engine.Position:0.0} s");
        }

        _session.PlayPause();
    }

    // 1080p at 175 percent leaves 1097x569 above the taskbar. With the work area cut down to that the list of keys scrolls and keeps its button.
    private static async Task LowScreen()
    {
        var scale = System.Windows.Media.VisualTreeHelper.GetDpi(_window).DpiScaleX;
        var work = System.Windows.Forms.Screen.PrimaryScreen!.WorkingArea;
        var whole = new Native.Rect { Left = work.Left, Top = work.Top, Right = work.Right, Bottom = work.Bottom };
        var low = new Native.Rect { Left = work.Left, Top = work.Top, Right = work.Left + (int)(1097 * scale), Bottom = work.Top + (int)(569 * scale) };
        SystemParametersInfoW(SetWorkArea, 0, ref low, 0);
        try
        {
            await Wait(600);
            if (_window.MinHeight > 569)
            {
                Problems.Add($"with 569 above the taskbar the window cannot be made lower than {_window.MinHeight:0}");
            }

            var shown = _window.Dispatcher.BeginInvoke(() => Click("ShowShortcuts"));
            await Wait(800);
            Key(0x23);
            await Shot("49-shortcuts-low-screen");
            var dialog = System.Windows.Application.Current.Windows.OfType<VideoPlayer.App.ShortcutsDialog>().Single();
            var button = (System.Windows.FrameworkElement)dialog.FindName("CloseButton");
            var top = dialog.PointToScreen(default).Y;
            var end = button.PointToScreen(new System.Windows.Point(0, button.ActualHeight)).Y;
            var scrolled = ((Controls.ScrollViewer)dialog.FindName("ShortcutScroll")).VerticalOffset;
            if (top < low.Top || end > low.Bottom || scrolled <= 0)
            {
                Problems.Add($"단축키 on a low screen goes from {top:0} to {end:0} of {low.Bottom} and is scrolled by {scrolled:0}");
            }

            CloseDialogs();
            await shown;
        }
        finally
        {
            CloseDialogs();
            SystemParametersInfoW(SetWorkArea, 0, ref whole, 0);
        }
    }

    private const uint SetWorkArea = 0x2F;

    [DllImport("user32.dll")]
    private static extern bool SystemParametersInfoW(uint action, uint value, ref Native.Rect area, uint tell);

    // The end of a video that has another episode after it.
    private static async Task Countdown(string path)
    {
        Open(path);
        await Wait(1200);
        _session.SeekAbsolute(_session.Engine.Duration - 1);
        for (var i = 0; i < 50 && !_session.Shell.NextEpisode.AutoNextPending; i++)
        {
            await Wait(100);
        }

        if (!_session.Shell.NextEpisode.AutoNextPending)
        {
            throw new InvalidOperationException($"no countdown to the next title at {_session.Engine.Position:0.0} of {_session.Engine.Duration:0.0} s (repeat: {_session.PlaybackLoopOn})");
        }

        await Wait(300);
    }

    private static async Task TabTo(string name, int presses)
    {
        for (var i = 0; i < presses; i++)
        {
            Key(0x09);
            await Wait(200);
        }

        if (!Find(name).IsKeyboardFocused)
        {
            Problems.Add($"Tab does not reach {name}: the keyboard is on {Keyboard.FocusedElement}");
        }
    }

    private static void Set(string field, object value)
        => (_window.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic) ?? throw new MissingFieldException(field)).SetValue(_window, value);
}
