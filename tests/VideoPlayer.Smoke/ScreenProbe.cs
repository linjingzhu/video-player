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
        await Front();
        await Shot("01-start");
        await Step("start, smallest window", async () => { Size(960, 600); await Shot("02-start-small"); Size(1280, 800); });

        await Step("playing", async () =>
        {
            Open(first);
            await Wait(2500);
            await Pointer(0.5, 0.5);
            await Shot("03-playing");
            await Pointer(0.35, 0.965);
            await Shot("04-hover-seek");
        });
        await Step("paused", async () =>
        {
            if (!_session.Shell.IsPaused)
            {
                Click("PlayButton");
            }

            await Pointer(0.5, 0.5);
            await Shot("05-paused");
        });
        await Step("marks, repeat, speed", async () =>
        {
            _session.SeekAbsolute(6);
            Click("RangeStartButton");
            _session.SeekAbsolute(20);
            Click("RangeEndButton");
            Click("LoopPlaybackButton");
            _session.SetSpeed(1.25);
            await Shot("06-range-repeat-speed");
        });
        await Step("keyboard focus", async () =>
        {
            for (var i = 0; i < 4; i++)
            {
                Key(0x09);
                await Wait(120);
            }

            await Shot("07-keyboard-focus");
            Key(0x1B);
        });

        await Step("quick menu", async () =>
        {
            Click("QuickMenuButton");
            await Shot("10-quick-menu");
            Key(0x1B);
            await Wait(300);
            foreach (var (name, call) in new[] { ("11-quick-subtitles", "ShowQuickSubtitleMenu"), ("12-quick-aspect", "ShowQuickAspectMenu"), ("13-quick-adjust", "ShowQuickAdjustmentMenu"), ("14-quick-settings", "ShowQuickSettingsMenu") })
            {
                Click("QuickMenuButton");
                await Wait(200);
                Call(call);
                await Shot(name);
                Key(0x1B);
                await Wait(200);
                Key(0x1B);
                await Wait(200);
            }
        });
        await Step("menu", async () =>
        {
            Call("OpenStageMenuFromKeyboard");
            await Shot("15-menu");
            var menu = ((Controls.Button)_window.FindName("QuickMenuButton")).ContextMenu!;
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
            _session.SetClipFormat(VideoPlayer.Core.Clip.ClipFormat.Gif);
            Call("RefreshShell");
            await Shot("21-clip-sheet-gif");
            Click("ClipCancel_Click");
        });
        await Step("capture sheet", async () => { Click("CaptureMenu_Click"); await Shot("22-capture-sheet"); Click("CaptureCancel_Click"); });
        await Step("subtitle sheet", async () => { Click("SubtitlesMenu_Click"); await Shot("23-subtitle-sheet"); Key(0x1B); await Wait(300); });
        await Step("skip seconds sheet", async () => { Click("JumpSecondsMenu_Click"); await Shot("24-jump-sheet"); Click("JumpSecondsCancel_Click"); });
        await Step("small window sheets", async () =>
        {
            Size(700, 420);
            await Wait(500);
            await Shot("25-small-paused");
            Click("ClipSaveMenu_Click");
            await Shot("26-small-clip-sheet");
            Click("ClipCancel_Click");
            Click("CaptureMenu_Click");
            await Shot("27-small-capture-sheet");
            Click("CaptureCancel_Click");
            Click("JumpSecondsMenu_Click");
            await Shot("28-small-jump-sheet");
            Click("JumpSecondsCancel_Click");
            Click("SubtitlesMenu_Click");
            await Shot("29-small-subtitle-sheet");
            Key(0x1B);
            Size(1280, 800);
            await Wait(300);
        });

        await Step("playlist", async () =>
        {
            Click("ToggleSidebar_Click");
            await Wait(600);
            await Pointer(0.9, 0.3);
            await Shot("30-playlist");
            Click("PlaylistView_Click");
            await Wait(2500);
            await Shot("31-playlist-thumbnails");
            Click("PlaylistView_Click");
            var list = (Controls.ListBox)_window.FindName("SidebarList");
            Call("RemoveSidebarItem", list.Items.OfType<Controls.ListBoxItem>().Last(static row => row.IsEnabled).Tag);
            await Shot("32-playlist-undo");
            Click("ClearPlaylist_Click");
            await Shot("33-playlist-clear");
            Click("ToggleSidebar_Click");
        });

        await Step("messages", async () =>
        {
            Click("Snapshot_Click");
            await Wait(900);
            await Shot("40-banner-snapshot");
            _session.ToggleMute();
            Call("RefreshShell");
            await Shot("41-muted");
            _session.ToggleMute();
            _session.SeekAbsolute(35);
            Click("PlayButton");
            await Shot("42-next-episode");
            Click("PlayButton");
            Open(Path.Combine(_media, "없는 영상.mp4"));
            await Shot("43-open-failed");
        });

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
        await Step("upright video", async () =>
        {
            Open(Path.Combine(_media, "기타", "세로 영상.mp4"));
            await Wait(2500);
            await Pointer(0.5, 0.5);
            await Shot("51-upright");
            _session.SeekAbsolute(3);
            Click("PlayButton");
            Click("SubtitlesMenu_Click");
            await Shot("52-upright-subtitles");
            Key(0x1B);
        });

        await Step("cancel a clip save with Esc", CancelClip);

        await Dialog("60-shortcuts", "ShowShortcuts");
        await Dialog("61-open-url", "OpenUrl_Click");
        await Dialog("62-youtube-list-empty", "YouTubeListSheet_Click");
        _session.AddYouTubeLinks("https://youtu.be/AAAAAAAAAAA https://youtu.be/BBBBBBBBBBB https://youtu.be/CCCCCCCCCCC", null);
        await Dialog("63-youtube-list", "YouTubeListSheet_Click");

        await Step("series page", async () => { Call("OpenFolderPage", _media); await Wait(1200); await Shot("70-series"); Size(960, 600); await Shot("71-series-small"); });
        await Step("fullscreen dialogs", async () => { Size(1280, 800); Click("SeriesBack_Click"); await Shot("72-back"); });
    }

    // Esc has to stop ffmpeg, remove the unfinished file and say so.
    private static async Task CancelClip()
    {
        var folder = Directory.CreateTempSubdirectory("ieseo-clips-").FullName;
        Open(Path.Combine(_media, "기타", "긴 영상.mp4"));
        await Wait(1500);
        _session.SeekAbsolute(1);
        Click("RangeStart_Click");
        _session.SeekAbsolute(_session.Engine.Duration - 2);
        Click("RangeEnd_Click");
        _session.SetClipFolder(folder);
        Click("ClipSaveMenu_Click");
        _session.SetClipFormat(VideoPlayer.Core.Clip.ClipFormat.Exact);
        Call("RefreshShell");
        Click("ClipSave_Click");
        await Shot("44-clip-saving", 1200);
        var running = _session.Shell.ClipBanner.Text;
        var writing = Directory.GetFiles(folder).Length;
        Key(0x1B);
        await Wait(1500);
        await Shot("45-clip-cancelled");
        var after = _session.Shell.ClipBanner.Text;
        if (writing != 1 || !running.Contains("Esc", StringComparison.Ordinal) || Directory.GetFiles(folder).Length != 0 || !after.Contains("취소", StringComparison.Ordinal))
        {
            Problems.Add($"Esc did not cancel the clip save: '{running}', {writing} file while saving; '{after}', {Directory.GetFiles(folder).Length} left");
        }

        Click("ClipCancel_Click");
    }

    private static async Task Step(string name, Func<Task> body)
    {
        try
        {
            await body();
        }
        catch (Exception ex)
        {
            Problems.Add($"{name}: {(ex as TargetInvocationException)?.InnerException ?? ex}");
        }

        await Wait(250);
    }

    // ShowDialog pumps its own loop; the picture is taken from inside it.
    private static Task Dialog(string name, string handler) => Step(name, async () =>
    {
        var shown = _window.Dispatcher.BeginInvoke(new Action(() => Click(handler)));
        await Shot(name, 900);
        foreach (var dialog in System.Windows.Application.Current.Windows.OfType<System.Windows.Window>().Where(static window => window != _window && window.IsVisible).ToList())
        {
            dialog.Close();
        }

        await shown;
    });

    private static void Open(string path) => Call("OpenPaths", (IEnumerable<string>)[path]);

    private static void Size(double width, double height)
    {
        _window.Width = width;
        _window.Height = height;
        _window.Left = 40;
        _window.Top = 20;
    }

    // A button of the window by name, or a handler of the window by name.
    private static void Click(string name)
    {
        if (name.Contains('_', StringComparison.Ordinal) || _window.FindName(name) is not Controls.Primitives.ButtonBase button)
        {
            Call(name, _window, new System.Windows.RoutedEventArgs(Controls.Primitives.ButtonBase.ClickEvent, _window));
            return;
        }

        button.RaiseEvent(new System.Windows.RoutedEventArgs(Controls.Primitives.ButtonBase.ClickEvent, button));
    }

    private static void Call(string method, params object[] arguments)
    {
        var found = _window.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            .FirstOrDefault(candidate => candidate.Name == method)
            ?? throw new MissingMethodException(method);
        found.Invoke(_window, arguments[..found.GetParameters().Length]);
    }

    private static Task Wait(int milliseconds) => Task.Delay(milliseconds);

    private static async Task Pointer(double x, double y)
    {
        var at = _window.PointToScreen(new System.Windows.Point(_window.ActualWidth * x, _window.ActualHeight * y));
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
        Console.WriteLine($"active={_window.IsActive} screen={System.Windows.SystemParameters.PrimaryScreenWidth}x{System.Windows.SystemParameters.PrimaryScreenHeight}");
        if (!_window.IsActive)
        {
            Problems.Add("the window did not become active, so the panels over the picture are missing");
        }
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
                && title.ToString().StartsWith("HwndWrapper", StringComparison.Ordinal)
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
        public static extern void keybd_event(byte key, byte scan, uint flags, nuint extra);
    }
}
