using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Threading;
using VideoPlayer.Core.Playback;
using Controls = System.Windows.Controls;

namespace VideoPlayer.Smoke;

/// <summary>
/// Opens the real application, puts it in each state a person meets and saves what the screen shows as PNG files, for a design review.
/// It answers "what does this screen look like" on an SDR runner at 100% scale. The pictures are looked at, not compared; the run fails
/// only when a step throws or one of its few behaviour checks does. Started by IESEO_SHOTS=&lt;folder&gt;; IESEO_SHOTS_MEDIA holds the clips.
/// </summary>
internal static class ScreenProbe
{
    private static readonly List<string> Problems = [];
    private static readonly Stopwatch Clock = Stopwatch.StartNew();
    private static string _out = "";
    private static string _media = "";
    private static System.Windows.Window _window = null!;
    private static PlaybackSession _session = null!;

    public static int Run(string output)
    {
        _out = Directory.CreateDirectory(output).FullName;
        _media = Environment.GetEnvironmentVariable("IESEO_SHOTS_MEDIA") ?? "";
        var data = Directory.CreateTempSubdirectory("ieseo-shots-").FullName;
        Environment.SetEnvironmentVariable("IESEO_DATA_DIR", data);
        Environment.SetEnvironmentVariable("IESEO_SKIP_STARTUP_SHEET", "1");

        var app = new VideoPlayer.App.App();
        app.Startup += (_, _) => app.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(async () =>
        {
            try
            {
                _window = app.MainWindow!;
                _session = (PlaybackSession)_window.GetType().GetField("_session", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(_window)!;
                await Tour();
            }
            catch (Exception ex)
            {
                Problems.Add("tour stopped: " + ex);
            }

            _window.Close();
        }));
        app.Run();

        foreach (var problem in Problems)
        {
            Console.WriteLine("FAIL: screens: " + problem);
        }

        var count = Directory.GetFiles(_out, "*.png").Length;
        Console.WriteLine($"SCREENS: {count} pictures, {Problems.Count} problems");
        return Problems.Count == 0 && count > 0 ? 0 : 1;
    }

    private static async Task Tour()
    {
        var first = Path.Combine(_media, "봄날의 기록 S01E01 첫 만남.mp4");
        var bright = Path.Combine(_media, "봄날의 기록 S01E03 돌아오는 길.mp4");
        await Front();
        await Step("start", async () =>
        {
            await Shot("01-start");
            await PointerOn(Find("EmptyOpenFileButton"));
            await Shot("02-start-hover");
            Size(960, 600);
            await Shot("03-start-small");
            Size(1280, 800);
        });

        await Step("playing", async () =>
        {
            Open(first);
            await Wait(2500);
            await Pointer(0.5, 0.5);
            await Shot("04-playing");
            await PointerOn(Find("SeekSlider"), 0.4);
            await Shot("05-hover-seek");
        });
        await Step("dragging the seek bar", async () =>
        {
            Native.mouse_event(2, 0, 0, 0, 0);
            await PointerOn(Find("SeekSlider"), 0.7);
            await Shot("06-drag-seek");
            Native.mouse_event(4, 0, 0, 0, 0);
            await Wait(300);
        });
        await Step("paused", async () =>
        {
            if (!_session.Shell.IsPaused)
            {
                Click("PlayButton");
            }

            await Pointer(0.5, 0.5);
            await Shot("07-paused");
        });
        await Step("marks, repeat, speed", async () =>
        {
            await Seek(6);
            Click("RangeStartButton");
            await Seek(20);
            Click("RangeEndButton");
            Click("LoopPlaybackButton");
            _session.SetSpeed(1.25);
            await Shot("08-range-repeat-speed");
        });
        await Step("keyboard focus", async () =>
        {
            foreach (var name in new[] { "09-focus-1", "09-focus-2" })
            {
                for (var i = 0; i < 6; i++)
                {
                    Key(0x09);
                    await Wait(120);
                }

                await Shot(name);
            }

            Key(0x1B);
        });

        await Step("quick menu", async () =>
        {
            Click("QuickMenuButton");
            await Shot("10-quick-menu");
            Key(0x1B);
            await Wait(300);
        });
        foreach (var (name, tile) in new[] { ("11-quick-subtitles", "SubtitleLanguageTile"), ("12-quick-aspect", "AspectRatioTile"), ("13-quick-adjust", "VideoAdjustmentTile"), ("14-quick-settings", "SettingsTile") })
        {
            await Step(name, async () =>
            {
                Click("QuickMenuButton");
                await Wait(400);
                Press((Controls.Button)((Controls.UserControl)Find("QuickMenuPanelControl")).FindName(tile));
                await Shot(name);
                Key(0x1B);
                await Wait(300);
            });
        }

        await Step("menu", async () =>
        {
            Call("OpenStageMenuFromKeyboard");
            await Shot("15-menu");
            var menu = ((Controls.Button)Find("QuickMenuButton")).ContextMenu!;
            foreach (var item in menu.Items.OfType<Controls.MenuItem>().Where(static item => item.HasItems && item.IsEnabled).ToList())
            {
                item.IsSubmenuOpen = true;
                await Shot($"16-submenu-{menu.Items.IndexOf(item):00}");
                item.IsSubmenuOpen = false;
            }

            menu.IsOpen = false;
            await Wait(300);
        });

        await Step("clip sheet", async () =>
        {
            Click("ClipSaveMenu_Click");
            await Shot("20-clip-sheet");
            RequireDrawn("ClipSheet");
            _session.SetClipFormat(VideoPlayer.Core.Clip.ClipFormat.Gif);
            Call("RefreshShell");
            await Shot("21-clip-sheet-gif");
            Click("ClipCancel_Click");
        });
        await Step("capture sheet", async () =>
        {
            Click("CaptureMenu_Click");
            await Shot("22-capture-sheet");
            RequireDrawn("CaptureSheet");
            Click("CaptureCountPlus_Click");
            await Shot("22-capture-sheet-2");
            Click("CaptureCancel_Click");
        });
        await Step("subtitle sheet", async () => { Click("SubtitlesMenu_Click"); await Shot("23-subtitle-sheet"); Key(0x1B); await Wait(300); });
        await Step("skip seconds sheet", async () => { Click("JumpSecondsMenu_Click"); await Shot("24-jump-sheet"); Click("JumpSecondsCancel_Click"); });

        await Step("playlist", async () =>
        {
            Click("ToggleSidebar_Click");
            await Wait(600);
            await PointerOn(Find("SidebarList"), 0.5, 0.14);
            await Shot("30-playlist");
            Click("PlaylistView_Click");
            await Wait(2500);
            await Shot("31-playlist-thumbnails");
            Click("PlaylistView_Click");
            var list = (Controls.ListBox)Find("SidebarList");
            Call("RemoveSidebarItem", list.Items.OfType<Controls.ListBoxItem>().Last(static row => row.IsEnabled).Tag);
            await Shot("32-playlist-undo");
            await Modal("33-playlist-clear", () => Click("ClearPlaylist_Click"));
            Click("ToggleSidebar_Click");
        });

        await Step("notices", async () =>
        {
            Click("Snapshot_Click");
            await Wait(900);
            await Shot("40-banner-snapshot");
            RequireDrawn("CaptureBanner");
            _session.ToggleMute();
            Call("RefreshShell");
            await Shot("41-muted");
            _session.ToggleMute();
        });
        await Step("next episode", async () =>
        {
            Click("LoopPlaybackButton");
            _session.SetSpeed(1);
            await Seek(33);
            Click("PlayButton");
            await Shot("42-next-episode", 900);
            if (!_session.Shell.NextEpisode.ShowCta || Find("NextCtaButton") is not { IsVisible: true })
            {
                Problems.Add($"다음 화 is not offered at {_session.Engine.Position:0.0} of {_session.Engine.Duration:0.0} s (another episode: {_session.Shell.Transport.HasNext})");
            }

            RequireDrawn("NextCtaButton");
            await PointerOn(Find("NextCtaButton"));
            await Shot("42-next-episode-hover");
            Click("PlayButton");
        });
        await Step("bright picture", async () =>
        {
            Open(bright);
            await Wait(2000);
            await Pointer(0.5, 0.5);
            await Shot("43-bright-playing");
            RequireRoundCorners("TransportBar");
            Click("PlayButton");
            _session.SkipForward();
            Call("RefreshShell");
            await Shot("44-bright-paused");
            await PointerOn(Find("VolumeSlider"), 0.5);
            Native.mouse_event(0x800, 0, 0, unchecked((uint)-120), 0);
            await Shot("45-bright-volume");
        });
        await Step("a file that is not there", async () => { Open(Path.Combine(_media, "없는 영상.mp4")); await Shot("46-open-failed"); });
        await Step("an address without yt-dlp", async () => { _session.OpenUrl("https://youtu.be/AAAAAAAAAAA"); await Shot("47-youtube-missing", 1200); });

        await Step("fullscreen", async () =>
        {
            Open(first);
            await Wait(1200);
            Click("Fullscreen_Click");
            await Pointer(0.5, 0.6);
            await Shot("50-fullscreen");
            Click("Fullscreen_Click");
            await Wait(400);
        });
        await Step("pointer and picture: clicks", PictureClicks);
        await Step("pointer and picture: rest and seek bar", PointerAtRest);
        await Step("upright video", async () =>
        {
            Open(Path.Combine(_media, "기타", "세로 영상.mp4"));
            await Wait(2500);
            await Pointer(0.5, 0.5);
            _session.SetSpeed(1.25);
            Click("PlayButton");
            await Shot("51-upright");
            _session.SetSpeed(1);
            Click("Snapshot_Click");
            await Wait(900);
            Click("LoopPlaybackButton");
            await Shot("51-upright-notices");
            Click("LoopPlaybackButton");
            Click("SubtitlesMenu_Click");
            await Shot("52-upright-subtitles");
            Key(0x1B);
            await Wait(200);
            Click("ClipSaveMenu_Click");
            await Shot("53-upright-clip-sheet");
            Click("ClipCancel_Click");
            Click("CaptureMenu_Click");
            await Shot("54-upright-capture-sheet");
            Click("CaptureCancel_Click");
            Click("QuickMenuButton");
            await Shot("55-upright-quick-menu");
            Key(0x1B);
        });

        await Step("cancel a clip save with Esc", CancelClip);

        await Dialog("60-shortcuts", "ShowShortcuts");
        await Dialog("61-open-url", "OpenUrl_Click");
        await Dialog("62-youtube-list-empty", "YouTubeListSheet_Click");
        _session.AddYouTubeLinks("https://youtu.be/AAAAAAAAAAA https://youtu.be/BBBBBBBBBBB https://youtu.be/CCCCCCCCCCC", null);
        await Dialog("63-youtube-list", "YouTubeListSheet_Click");

        await Step("series page", async () =>
        {
            Size(1280, 800);
            Call("OpenFolderPage", _media);
            await Wait(1200);
            await Shot("70-series");
            Size(960, 600);
            await Shot("71-series-small");
            Call("OpenFolderPage", Directory.CreateDirectory(Path.Combine(_media, "빈 폴더")).FullName);
            await Shot("72-series-empty");
        });
    }

    // Esc has to stop ffmpeg, remove the unfinished file and say so.
    private static async Task CancelClip()
    {
        var folder = Directory.CreateTempSubdirectory("ieseo-clips-").FullName;
        Open(Path.Combine(_media, "기타", "긴 영상.mp4"));
        await Wait(1500);
        await Seek(1);
        Click("RangeStart_Click");
        await Seek(_session.Engine.Duration - 2);
        Click("RangeEnd_Click");
        _session.SetClipFolder(folder);
        Click("ClipSaveMenu_Click");
        _session.SetClipFormat(VideoPlayer.Core.Clip.ClipFormat.Exact);
        Call("RefreshShell");
        Click("ClipSave_Click");
        await Shot("56-clip-saving", 1200);
        var running = _session.Shell.ClipBanner.Text;
        var writing = Directory.GetFiles(folder).Length;
        Key(0x1B);
        await Wait(1500);
        await Shot("57-clip-cancelled");
        var after = _session.Shell.ClipBanner.Text;
        if (writing != 1 || !running.Contains("Esc", StringComparison.Ordinal) || Directory.GetFiles(folder).Length != 0 || !after.Contains("취소", StringComparison.Ordinal))
        {
            Problems.Add($"Esc did not cancel the clip save: '{running}', {writing} file while saving; '{after}', {Directory.GetFiles(folder).Length} left");
        }

        Click("ClipCancel_Click");
    }

    private static async Task Step(string name, Func<Task> body)
    {
        Console.WriteLine($"{Clock.Elapsed.TotalSeconds,6:0.0}s {name}");
        try
        {
            var run = body();
            if (await Task.WhenAny(run, Wait(25_000)) != run)
            {
                Problems.Add($"{name}: did not finish in 25 seconds");
                CloseDialogs();
                Key(0x1B);
                return;
            }

            await run;
        }
        catch (Exception ex)
        {
            Problems.Add($"{name}: {(ex as TargetInvocationException)?.InnerException ?? ex}");
        }

        await Wait(250);
    }

    // ShowDialog and MessageBox.Show pump their own loop; the picture is taken from inside it.
    private static async Task Modal(string name, Action open, int settle = 900)
    {
        var shown = _window.Dispatcher.BeginInvoke(open);
        await Shot(name, settle);
        CloseDialogs();
        Key(0x1B);
        await shown;
    }

    private static Task Dialog(string name, string handler) => Step(name, () => Modal(name, () => Click(handler)));

    private static void CloseDialogs()
    {
        foreach (var dialog in System.Windows.Application.Current.Windows.OfType<System.Windows.Window>().Where(static window => window != _window && window.IsVisible).ToList())
        {
            dialog.Close();
        }
    }

    private static void Open(string path) => Call("OpenPaths", (IEnumerable<string>)[path]);

    private static void Size(double width, double height)
    {
        _window.Width = width;
        _window.Height = height;
        _window.Left = 40;
        _window.Top = 20;
    }

    private static System.Windows.FrameworkElement Find(string name)
        => _window.FindName(name) as System.Windows.FrameworkElement ?? throw new MissingMemberException(name);

    // A button of the window by name, or a handler of the window by name.
    private static void Click(string name)
    {
        if (name.Contains('_', StringComparison.Ordinal) || _window.FindName(name) is not Controls.Primitives.ButtonBase button)
        {
            Call(name, _window, new System.Windows.RoutedEventArgs(Controls.Primitives.ButtonBase.ClickEvent, _window));
            return;
        }

        Press(button);
    }

    private static void Press(Controls.Primitives.ButtonBase button)
        => button.RaiseEvent(new System.Windows.RoutedEventArgs(Controls.Primitives.ButtonBase.ClickEvent, button));

    private static void Call(string method, params object[] arguments)
    {
        var found = _window.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            .FirstOrDefault(candidate => candidate.Name == method)
            ?? throw new MissingMethodException(method);
        found.Invoke(_window, arguments[..found.GetParameters().Length]);
    }

    private static Task Wait(int milliseconds) => Task.Delay(milliseconds);

    // The engine answers a seek a moment later; a mark set before that would still be the old place.
    private static Task Seek(double seconds)
    {
        _session.SeekAbsolute(seconds);
        return Wait(700);
    }

    private static Task Pointer(double x, double y) => PointerOn(_window, x, y);

    private static async Task PointerOn(System.Windows.FrameworkElement element, double x = 0.5, double y = 0.5)
    {
        var at = element.PointToScreen(new System.Windows.Point(element.ActualWidth * x, element.ActualHeight * y));
        Native.SetCursorPos((int)at.X - 3, (int)at.Y);
        await Wait(60);
        Native.SetCursorPos((int)at.X, (int)at.Y);
        await Wait(400);
    }

    private static void Key(byte code)
    {
        Native.keybd_event(code, 0, 0, 0);
        Native.keybd_event(code, 0, 2, 0);
    }

    private static async Task Front()
    {
        var handle = new System.Windows.Interop.WindowInteropHelper(_window).Handle;
        // Windows lets a process take the foreground only right after input; a tapped Alt counts.
        Native.keybd_event(0x12, 0, 0, 0);
        Native.SetForegroundWindow(handle);
        Native.keybd_event(0x12, 0, 2, 0);
        _window.Activate();
        Size(1280, 800);
        await Wait(1200);
        Console.WriteLine($"active={_window.IsActive} screen={System.Windows.SystemParameters.PrimaryScreenWidth}x{System.Windows.SystemParameters.PrimaryScreenHeight} render tier={System.Windows.Media.RenderCapability.Tier >> 16}");
        if (!_window.IsActive)
        {
            Problems.Add("the window did not become active, so the panels over the picture are missing");
        }
    }

    // One click plays or pauses, two are fullscreen and nothing else. A press that closes a menu, brings the window to the front or drags it is no click.
    private static async Task PictureClicks()
    {
        Open(Path.Combine(_media, "기타", "긴 영상.mp4"));
        await Wait(1500);
        await Pointer(0.5, 0.45);
        Expect(!_session.Shell.IsPaused, "the long video does not play");
        await ClickHere();
        Expect(_session.Shell.IsPaused, "a click on the picture did not pause");
        await ClickHere();
        Expect(!_session.Shell.IsPaused, "a click on the paused picture did not play");

        await ClickHere(2);
        Expect(!_session.Shell.SidebarAvailable && !_session.Shell.IsPaused, $"a double click: fullscreen {!_session.Shell.SidebarAvailable}, paused {_session.Shell.IsPaused}");
        await ClickHere(2);
        Expect(_session.Shell.SidebarAvailable && !_session.Shell.IsPaused, $"a double click in fullscreen: window {_session.Shell.SidebarAvailable}, paused {_session.Shell.IsPaused}");

        await Pointer(0.5, 0.45);
        Native.mouse_event(8, 0, 0, 0, 0);
        Native.mouse_event(16, 0, 0, 0, 0);
        await Wait(700);
        var menu = ((Controls.Button)Find("QuickMenuButton")).ContextMenu!;
        Expect(menu.IsOpen, "a right click on the picture opened no menu");
        await Pointer(0.3, 0.4);
        await ClickHere();
        Expect(!menu.IsOpen && !_session.Shell.IsPaused, $"a click beside the menu: menu open {menu.IsOpen}, paused {_session.Shell.IsPaused}");

        var other = new System.Windows.Window { Width = 200, Height = 120, Left = System.Windows.SystemParameters.PrimaryScreenWidth - 220, Top = 0, ShowInTaskbar = false };
        other.Show();
        await Wait(600);
        Expect(!_window.IsActive, "the second window did not come to the front");
        await ClickHere();
        Expect(_window.IsActive && !_session.Shell.IsPaused, $"a click that brings the window to the front: active {_window.IsActive}, paused {_session.Shell.IsPaused}");
        other.Close();

        var left = _window.Left;
        var at = System.Windows.Forms.Cursor.Position;
        Native.mouse_event(2, 0, 0, 0, 0);
        foreach (var x in new[] { 10, 30, 50 })
        {
            await Wait(80);
            Native.SetCursorPos(at.X + x, at.Y);
        }

        Native.mouse_event(4, 0, 0, 0, 0);
        await Wait(System.Windows.Forms.SystemInformation.DoubleClickTime + 400);
        Expect(_window.Left > left + 10 && !_session.Shell.IsPaused, $"a drag of the picture: moved {_window.Left - left:0}, paused {_session.Shell.IsPaused}");
        _window.Left = left;
    }

    // The pointer leaves a playing picture after three idle seconds and is back with the first move. The seek bar says the time under a
    // pointer that came with two moves and rests, in a video without chapters too, and a key on a focused gauge goes one step of its own.
    private static async Task PointerAtRest()
    {
        await Pointer(0.5, 0.45);
        var shown = SystemPointer();
        await Wait(3700);
        var hidden = (bool)Field("_pointerHidden")!;
        var away = SystemPointer();
        var at = System.Windows.Forms.Cursor.Position;
        Native.SetCursorPos(at.X + 4, at.Y);
        await Wait(150);
        var back = !(bool)Field("_pointerHidden")!;
        Console.WriteLine($"         pointer over the picture: system says {shown}, after the rest {away}, after a move {SystemPointer()}");
        Expect(hidden && back, $"the pointer over a playing picture: hidden after 3 seconds {hidden}, back with a move {back}");

        await Pointer(0.5, 0.5);
        var bar = Find("SeekSlider");
        await PointerOn(bar, 0.4);
        await Shot("48-seek-hint-plain");
        var length = _session.Shell.Transport.Duration;
        Expect(HintIs(0.4 * length), $"the seek bar says '{Hint()}' under a resting pointer, at 40% of {length:0} s");
        if (Field("_seekHint") is Controls.ToolTip { IsOpen: true } hint)
        {
            var middle = hint.PointToScreen(new System.Windows.Point(hint.ActualWidth / 2, 0)).X;
            var pointer = System.Windows.Forms.Cursor.Position.X;
            Expect(Math.Abs(middle - pointer) < 3, $"the time over the seek bar is centred on {middle:0}, the pointer is at {pointer}");
        }

        Native.mouse_event(2, 0, 0, 0, 0);
        await PointerOn(bar, 0.7);
        await Shot("49-seek-drag-plain");
        var reads = ((Controls.TextBlock)Find("OverlayTime")).Text;
        Expect(HintIs(0.7 * length) && reads.StartsWith(Hint() + " / ", StringComparison.Ordinal), $"dragging to 70% of {length:0} s says '{Hint()}' over the bar and '{reads}' on it");
        Native.mouse_event(4, 0, 0, 0, 0);
        await Wait(900);

        bar.Focus();
        var from = _session.Engine.Position;
        Key(0x27);
        await Wait(700);
        var went = _session.Engine.Position - from;
        Expect(Math.Abs(went - _session.JumpSeconds - 0.7) < 2, $"→ on the seek bar went {went:0.0} s, one step is {_session.JumpSeconds} s");

        var volume = Find("VolumeSlider");
        _session.SetVolume(0.5);
        Call("RefreshShell");
        volume.Focus();
        Key(0x26);
        await Wait(200);
        var says = ((Controls.TextBlock)Find("OverlaySkip")).Text;
        Expect(Math.Abs(_session.Engine.Volume - 0.55) < 0.006 && says.EndsWith("55", StringComparison.Ordinal), $"↑ on the volume at 50: {_session.Engine.Volume * 100:0}, the picture says '{says}'");
        Expect(volume.ActualHeight >= 28, $"the volume gauge can be hit on {volume.ActualHeight:0} px only");
        _session.SetVolume(1);
        Call("FocusStage");
    }

    private static async Task ClickHere(int times = 1)
    {
        for (var i = 0; i < times; i++)
        {
            Native.mouse_event(2, 0, 0, 0, 0);
            Native.mouse_event(4, 0, 0, 0, 0);
            await Wait(80);
        }

        await Wait(System.Windows.Forms.SystemInformation.DoubleClickTime + 400);
    }

    private static void Expect(bool holds, string otherwise)
    {
        if (!holds)
        {
            Problems.Add(otherwise);
        }
    }

    private static object? Field(string name)
        => (_window.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic) ?? throw new MissingFieldException(name)).GetValue(_window);

    private static string Hint() => Field("_seekHint") is Controls.ToolTip { IsOpen: true } hint ? hint.Content as string ?? "" : "";

    private static bool HintIs(double seconds) => TimeSpan.TryParse(Hint(), out var says) && Math.Abs(says.TotalSeconds - seconds) < 10;

    private static string SystemPointer()
    {
        var info = new Native.CursorInfo { Size = Marshal.SizeOf<Native.CursorInfo>() };
        return !Native.GetCursorInfo(ref info) ? "nothing" : info.Flags switch { 0 => "hidden", 1 => "showing", _ => "suppressed" };
    }

    // Glass that Windows does not round stands in a dark square: outside the rounded corner the picture has to show as it does beside the panel.
    private static void RequireRoundCorners(string name)
    {
        var at = Find(name).PointToScreen(new System.Windows.Point(0, 0));
        using var picture = new System.Drawing.Bitmap(4, 4);
        using (var graphics = System.Drawing.Graphics.FromImage(picture))
        {
            graphics.CopyFromScreen((int)at.X - 3, (int)at.Y - 3, 0, 0, picture.Size);
        }

        var beside = picture.GetPixel(0, 0).GetBrightness();
        var corner = picture.GetPixel(3, 3).GetBrightness();
        Expect(Math.Abs(beside - corner) < 0.15, $"the corner of {name} is not cut away: brightness {corner:0.00}, beside it {beside:0.00}");
    }

    // Everything this process shows: the window, its popups, menus and dialogs.
    private static async Task Shot(string name, int settle = 500)
    {
        await Wait(settle);
        var left = int.MaxValue;
        var top = int.MaxValue;
        var right = int.MinValue;
        var bottom = int.MinValue;
        var self = (uint)Environment.ProcessId;
        Native.EnumWindows((handle, _) =>
        {
            var title = new StringBuilder(64);
            Native.GetClassNameW(handle, title, 64);
            if (Native.GetWindowThreadProcessId(handle, out var owner) != 0 && owner == self && Native.IsWindowVisible(handle)
                && (title.ToString().StartsWith("HwndWrapper", StringComparison.Ordinal) || title.ToString() == "#32770")
                && Native.GetWindowRect(handle, out var rect) && rect.Right > rect.Left && rect.Bottom > rect.Top)
            {
                left = Math.Min(left, rect.Left);
                top = Math.Min(top, rect.Top);
                right = Math.Max(right, rect.Right);
                bottom = Math.Max(bottom, rect.Bottom);
            }

            return true;
        }, 0);
        var screen = System.Windows.Forms.SystemInformation.VirtualScreen;
        left = Math.Max(left - 8, screen.Left);
        top = Math.Max(top - 8, screen.Top);
        right = Math.Min(right + 8, screen.Right);
        bottom = Math.Min(bottom + 8, screen.Bottom);
        if (right <= left || bottom <= top)
        {
            Problems.Add(name + ": nothing is on the screen");
            return;
        }

        using var picture = new System.Drawing.Bitmap(right - left, bottom - top);
        using (var graphics = System.Drawing.Graphics.FromImage(picture))
        {
            graphics.CopyFromScreen(left, top, 0, 0, picture.Size);
        }

        picture.Save(Path.Combine(_out, name + ".png"), System.Drawing.Imaging.ImageFormat.Png);
        ReportCutPopups(name);
    }

    // The panels are nearly black and the sample videos are not: a panel that is open but was never painted lets the picture through.
    private static void RequireDrawn(string name)
    {
        var element = Find(name);
        if (!element.IsVisible)
        {
            Problems.Add(name + " is not showing");
            return;
        }

        var at = element.PointToScreen(new System.Windows.Point(0, 0));
        using var picture = new System.Drawing.Bitmap((int)element.ActualWidth, (int)element.ActualHeight);
        using (var graphics = System.Drawing.Graphics.FromImage(picture))
        {
            graphics.CopyFromScreen((int)at.X, (int)at.Y, 0, 0, picture.Size);
        }

        var dark = 0;
        var all = 0;
        for (var y = 2; y < picture.Height; y += 4)
        {
            for (var x = 2; x < picture.Width; x += 4)
            {
                var pixel = picture.GetPixel(x, y);
                all++;
                dark += Math.Max(pixel.R, Math.Max(pixel.G, pixel.B)) < 60 ? 1 : 0;
            }
        }

        if (dark < all * 0.6)
        {
            Problems.Add($"{name} is open and not drawn: {dark} of {all} points are panel, at {at.X:0},{at.Y:0} {picture.Width}x{picture.Height}");
        }
    }

    // A popup window that stayed smaller than its content shows only a part of it.
    private static void ReportCutPopups(string name)
    {
        foreach (var popup in _window.GetType().GetFields(BindingFlags.Instance | BindingFlags.NonPublic)
                     .Select(static field => field.GetValue(_window)).OfType<Controls.Primitives.Popup>().Where(static popup => popup.IsOpen))
        {
            if (popup.Child is not System.Windows.FrameworkElement child
                || System.Windows.PresentationSource.FromVisual(child) is not System.Windows.Interop.HwndSource source
                || !Native.GetWindowRect(source.Handle, out var rect))
            {
                continue;
            }

            Console.WriteLine($"         {name}: {popup.Name} {rect.Left},{rect.Top} {rect.Right - rect.Left}x{rect.Bottom - rect.Top}");
            var scale = source.CompositionTarget?.TransformToDevice.M11 ?? 1;
            var needs = new System.Windows.Size(child.DesiredSize.Width * scale, child.DesiredSize.Height * scale);
            var cut = rect.Right - rect.Left < needs.Width - 1.5 || rect.Bottom - rect.Top < needs.Height - 1.5;
            if (cut)
            {
                Problems.Add($"{name}: {popup.Name} is {rect.Right - rect.Left}x{rect.Bottom - rect.Top} but holds {needs.Width:0}x{needs.Height:0}");
            }
        }
    }

    private static class Native
    {
        public delegate bool WindowVisitor(nint handle, nint state);

        [StructLayout(LayoutKind.Sequential)]
        public struct Rect
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct CursorInfo
        {
            public int Size;
            public int Flags;
            public nint Cursor;
            public int X;
            public int Y;
        }

        [DllImport("user32.dll")]
        public static extern bool GetCursorInfo(ref CursorInfo info);

        [DllImport("user32.dll")]
        public static extern bool EnumWindows(WindowVisitor visitor, nint state);

        [DllImport("user32.dll")]
        public static extern uint GetWindowThreadProcessId(nint handle, out uint process);

        [DllImport("user32.dll")]
        public static extern bool IsWindowVisible(nint handle);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern int GetClassNameW(nint handle, StringBuilder text, int size);

        [DllImport("user32.dll")]
        public static extern bool GetWindowRect(nint handle, out Rect rect);

        [DllImport("user32.dll")]
        public static extern bool SetForegroundWindow(nint handle);

        [DllImport("user32.dll")]
        public static extern bool SetCursorPos(int x, int y);

        [DllImport("user32.dll")]
        public static extern void mouse_event(uint flags, uint x, uint y, uint data, nuint extra);

        [DllImport("user32.dll")]
        public static extern void keybd_event(byte key, byte scan, uint flags, nuint extra);
    }
}
