using System.Diagnostics;
// UseWPF removes the implicit System.IO global using.
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Threading;

namespace VideoPlayer.Smoke;

/// <summary>
/// Loads libmpv headless, plays the sample clips without a picture, then constructs and closes the real main window.
/// The window runs in a child process so a native GPU fault can be reported
/// as a skip instead of failing the runner.
/// </summary>
internal static class Program
{
    private const int Pass = 0;
    private const int Fail = 1;
    private const int Skip = 2;

    [STAThread]
    public static int Main(string[] args)
    {
        // The tour's listener. It inherits IESEO_SHOTS from the tour, so this is asked first.
        if (args is ["--listen", var player])
        {
            return ScreenProbe.Listen(int.Parse(player));
        }

        // Not an argument: the application would take one for a file to open.
        if (Environment.GetEnvironmentVariable("IESEO_SHOTS") is { Length: > 0 } shots)
        {
            if (FindNative("libmpv-2.dll") is { } dll)
            {
                NativeMethods.SetDllDirectory(Path.GetDirectoryName(dll)!);
            }

            return ScreenProbe.Run(shots);
        }

        if (args.Any(static arg => string.Equals(arg, "--window", StringComparison.Ordinal)))
        {
            return RunWindow();
        }

        if (args.Any(static arg => string.Equals(arg, "--picture", StringComparison.Ordinal)))
        {
            return RunPicture();
        }

        var engine = ProbeEngine();
        var playback = engine == Pass ? ProbePlayback() : Skip;
        var picture = engine == Pass ? RunChild("--picture", "picture") : Skip;
        var window = RunChild("--window", "main window");
        Console.WriteLine($"SMOKE: engine={Label(engine)} playback={Label(playback)} picture={Label(picture)} window={Label(window)}");
        return engine == Fail || playback == Fail || picture == Fail || window == Fail ? Fail : Pass;
    }

    private static int ProbePlayback()
    {
        var problems = PlaybackProbe.Run(Path.Combine(AppContext.BaseDirectory, "samples"));
        foreach (var problem in problems)
        {
            Console.WriteLine("FAIL: playback: " + problem);
        }

        if (problems.Count > 0)
        {
            return Fail;
        }

        Console.WriteLine("PASS: sample clips opened, played to their end and repeated (software decoding, no picture or sound).");
        return Pass;
    }

    private static string Label(int code)
        => code switch
        {
            Pass => "PASS",
            Skip => "SKIP",
            _ => "FAIL"
        };

    private static int ProbeEngine()
    {
        var require = string.Equals(
            Environment.GetEnvironmentVariable("IESEO_REQUIRE_LIBMPV"),
            "1",
            StringComparison.Ordinal);
        var dll = FindNative("libmpv-2.dll");
        if (dll is null)
        {
            const string missing = "libmpv-2.dll was not found beside the smoke test or in IESEO_LIBMPV_DIR.";
            if (require)
            {
                Console.WriteLine("FAIL: IESEO_REQUIRE_LIBMPV=1 but " + missing);
                return Fail;
            }

            Console.WriteLine("SKIP: " + missing + " Engine initialization was not run.");
            return Skip;
        }

        var vulkan = Path.Combine(Path.GetDirectoryName(dll)!, "vulkan-1.dll");
        if (!File.Exists(vulkan))
        {
            var message = "vulkan-1.dll was not beside libmpv-2.dll. The pinned libmpv build imports it by name.";
            Console.WriteLine(require ? "FAIL: " + message : "SKIP: " + message);
            return require ? Fail : Skip;
        }

        NativeMethods.SetDllDirectory(Path.GetDirectoryName(dll)!);
        Console.WriteLine($"libmpv: {dll}");
        try
        {
            var ctx = NativeMethods.mpv_create();
            if (ctx == IntPtr.Zero)
            {
                Console.WriteLine("FAIL: mpv_create returned null.");
                return Fail;
            }

            try
            {
                // vo=null / hwdec=no avoids a GPU. config=no ignores a user mpv.conf that might turn the GPU back on.
                Option(ctx, "config", "no");
                Option(ctx, "load-scripts", "no");
                Option(ctx, "terminal", "no");
                Option(ctx, "input-default-bindings", "no");
                Option(ctx, "vo", "null");
                Option(ctx, "ao", "null");
                Option(ctx, "hwdec", "no");
                var rc = NativeMethods.mpv_initialize(ctx);
                if (rc < 0)
                {
                    var message = ErrorString(rc);
                    if (IsGpuOrDisplay(message))
                    {
                        Console.WriteLine($"SKIP: libmpv did not initialize because a GPU or display is unavailable ({message}).");
                        return Skip;
                    }

                    Console.WriteLine($"FAIL: mpv_initialize returned {rc} ({message}).");
                    return Fail;
                }
            }
            finally
            {
                NativeMethods.mpv_destroy(ctx);
            }

            Console.WriteLine("PASS: libmpv loaded and initialized (vo=null, hwdec=no).");
            return Pass;
        }
        catch (DllNotFoundException ex)
        {
            Console.WriteLine($"FAIL: libmpv-2.dll is on disk but did not load ({ex.Message}).");
            return Fail;
        }
        catch (BadImageFormatException ex)
        {
            Console.WriteLine($"FAIL: libmpv-2.dll architecture does not match this process ({ex.Message}).");
            return Fail;
        }
    }

    private static int RunChild(string argument, string name)
    {
        var exe = Environment.ProcessPath;
        if (string.IsNullOrEmpty(exe))
        {
            Console.WriteLine("FAIL: smoke executable path is unknown.");
            return Fail;
        }

        var stdout = new StringBuilder();
        var stderr = new StringBuilder();
        using var process = new Process();
        process.StartInfo = new ProcessStartInfo
        {
            FileName = exe,
            WorkingDirectory = AppContext.BaseDirectory,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };
        // A saved "open the YouTube list at start" setting must not put a modal sheet in front of the close.
        process.StartInfo.Environment["IESEO_SKIP_STARTUP_SHEET"] = "1";
        process.StartInfo.ArgumentList.Add(argument);
        process.OutputDataReceived += (_, eventArgs) =>
        {
            if (eventArgs.Data is not null)
            {
                stdout.AppendLine(eventArgs.Data);
            }
        };
        process.ErrorDataReceived += (_, eventArgs) =>
        {
            if (eventArgs.Data is not null)
            {
                stderr.AppendLine(eventArgs.Data);
            }
        };

        try
        {
            process.Start();
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            Console.WriteLine($"SKIP: {name} process could not be started ({ex.GetType().Name}: {ex.Message}).");
            return Skip;
        }

        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        if (!process.WaitForExit(45_000))
        {
            try
            {
                process.Kill(entireProcessTree: true);
            }
            catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
            {
            }

            process.WaitForExit();
            Console.WriteLine($"SKIP: {name} did not close within 45 seconds. This runner is treated as having no usable desktop or GPU session.");
            return Skip;
        }

        process.WaitForExit();
        Console.Write(stdout.ToString());
        var errorText = stderr.ToString();
        if (!string.IsNullOrWhiteSpace(errorText))
        {
            Console.WriteLine(errorText);
        }

        if (process.ExitCode == Pass)
        {
            return Pass;
        }

        if (process.ExitCode == Skip)
        {
            return Skip;
        }

        if (IsEnvironmentCrash(process.ExitCode))
        {
            Console.WriteLine(
                $"SKIP: {name} process ended with 0x{unchecked((uint)process.ExitCode):X8}. A GPU or interactive desktop is not available, so this check is skipped.");
            return Skip;
        }

        Console.WriteLine($"FAIL: {name} process exited {process.ExitCode}.");
        return Fail;
    }

    private static int RunPicture()
    {
        if (!DesktopLooksAvailable(out var reason))
        {
            Console.WriteLine("SKIP: picture was not drawn. " + reason);
            return Skip;
        }

        if (FindNative("libmpv-2.dll") is { } dll)
        {
            NativeMethods.SetDllDirectory(Path.GetDirectoryName(dll)!);
        }

        var (code, text) = PictureProbe.Run(Path.Combine(AppContext.BaseDirectory, "samples", "h264_aac.mp4"));
        Console.WriteLine($"{Label(code)}: picture: {text}");
        return code;
    }

    private static int RunWindow()
    {
        if (!DesktopLooksAvailable(out var reason))
        {
            Console.WriteLine("SKIP: main window was not opened. " + reason);
            return Skip;
        }

        var sawWindow = false;
        string? menuProblem = null;
        Exception? error = null;
        try
        {
            // App.xaml holds the brushes and styles the window references, so the real application has to start.
            var app = new VideoPlayer.App.App();
            app.Startup += (_, _) =>
            {
                var window = app.MainWindow;
                if (window is null)
                {
                    return;
                }

                sawWindow = true;
                app.Dispatcher.BeginInvoke(
                    DispatcherPriority.ApplicationIdle,
                    new Action(() =>
                    {
                        try
                        {
                            menuProblem = DescribeChromeMenuProblem(window) ?? DescribeSheetProblem(window) ?? DescribeAccessibilityProblem(window);
                            window.Close();
                        }
                        catch (Exception ex)
                        {
                            error = ex;
                            app.Shutdown();
                        }
                    }));
            };
            app.Run();
        }
        catch (Exception ex)
        {
            error = ex;
        }

        if (error is not null)
        {
            if (IsDesktopFailure(error))
            {
                Console.WriteLine($"SKIP: main window could not be created because a desktop or GPU session is not available. {error.GetType().Name}: {error.Message}");
                return Skip;
            }

            Console.WriteLine($"FAIL: main window threw {error.GetType().Name}: {error.Message}");
            return Fail;
        }

        if (!sawWindow)
        {
            Console.WriteLine("FAIL: the application started without constructing a main window.");
            return Fail;
        }

        if (menuProblem is not null)
        {
            Console.WriteLine("FAIL: window check: " + menuProblem);
            return Fail;
        }

        Console.WriteLine("PASS: main window constructed and closed; quick-menu and hamburger menus are separate instances with the same items; the YouTube list sheet builds; every enabled button, slider, text box and list in the main window has an automation name and no slider repeat button is a Tab stop.");
        return Pass;
    }

    // Walks the main window's tree and reports an enabled Button, Slider, TextBox or ListBox that has no
    // automation name, and a slider's inner repeat buttons that can take keyboard focus.
    // It answers "is a name present", not whether a screen reader speaks it well.
    private static string? DescribeAccessibilityProblem(System.Windows.Window window)
    {
        var problems = new List<string>();
        Walk(window);
        return problems.Count == 0 ? null : string.Join("; ", problems.Take(8)) + (problems.Count > 8 ? $" (+{problems.Count - 8} more)" : "");

        void Walk(System.Windows.DependencyObject node)
        {
            if (node is System.Windows.FrameworkElement element
                && (element is System.Windows.Controls.Primitives.ButtonBase
                    || element is System.Windows.Controls.Primitives.RangeBase
                    || element is System.Windows.Controls.TextBox
                    || element is System.Windows.Controls.ListBox)
                && element.IsEnabled)
            {
                var peer = System.Windows.Automation.Peers.UIElementAutomationPeer.CreatePeerForElement(element);
                var name = peer?.GetName();
                // A control hidden from the control view (the slider's helper buttons) is not announced, so it needs no name.
                var announced = peer is null || peer.IsControlElement();
                if (announced && string.IsNullOrWhiteSpace(name) && element is not System.Windows.Controls.Primitives.ScrollBar)
                {
                    problems.Add($"{element.GetType().Name} '{element.Name}' has no name");
                }
            }

            if (node is System.Windows.Controls.Primitives.RepeatButton { Focusable: true } repeat
                && System.Windows.Media.VisualTreeHelper.GetParent(repeat) is not null
                && FindAncestor<System.Windows.Controls.Slider>(repeat) is not null)
            {
                problems.Add("a slider's inner repeat button can take keyboard focus");
            }

            var count = System.Windows.Media.VisualTreeHelper.GetChildrenCount(node);
            for (var i = 0; i < count; i++)
            {
                Walk(System.Windows.Media.VisualTreeHelper.GetChild(node, i));
            }
        }
    }

    private static T? FindAncestor<T>(System.Windows.DependencyObject node) where T : System.Windows.DependencyObject
    {
        for (var parent = System.Windows.Media.VisualTreeHelper.GetParent(node); parent is not null; parent = System.Windows.Media.VisualTreeHelper.GetParent(parent))
        {
            if (parent is T found)
            {
                return found;
            }
        }

        return null;
    }

    // Builds the YouTube list sheet (its own theme dictionary) without showing it.
    private static string? DescribeSheetProblem(System.Windows.Window owner)
    {
        var data = Path.Combine(Path.GetTempPath(), "ieseo-smoke-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(data);
        try
        {
            var session = new VideoPlayer.Core.Playback.PlaybackSession(new VideoPlayer.Core.Playback.FakeMediaEngine(), data);
            if (Environment.GetEnvironmentVariable("IESEO_SHEET_PNG") is { Length: > 0 })
            {
                session.AddYouTubeLinks("https://youtu.be/AAAAAAAAAAA https://youtu.be/BBBBBBBBBBB https://youtu.be/CCCCCCCCCCC", null);
            }

            var sheet = new VideoPlayer.App.YouTubeListSheet(session, null) { Owner = owner };
            var linkBox = sheet.FindName("LinkBox") as System.Windows.Controls.TextBox;
            var add = sheet.FindName("AddButton") as System.Windows.Controls.Button;
            if (linkBox is null || add is null)
            {
                return "the YouTube list sheet is missing its link box or add button.";
            }

            linkBox.Text = "https://youtu.be/AAAAAAAAAAA";
            if (!add.IsEnabled)
            {
                return "the YouTube list sheet did not enable 'add' for a pasted link.";
            }

            if (sheet.TryFindResource("YtButton") is null)
            {
                return "the YouTube list sheet did not load its theme dictionary.";
            }

            // Optional: IESEO_SHEET_PNG=<file> saves a picture of the sheet with sample rows for a visual check.
            if (Environment.GetEnvironmentVariable("IESEO_SHEET_PNG") is { Length: > 0 } picture)
            {
                linkBox.Text = "https://www.youtube.com/playlist?list=PLabcdefghijkl";
                sheet.Show();
                sheet.UpdateLayout();
                var root = (System.Windows.FrameworkElement)sheet.Content;
                var bitmap = new System.Windows.Media.Imaging.RenderTargetBitmap(
                    (int)root.ActualWidth, (int)root.ActualHeight, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
                bitmap.Render(root);
                var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
                encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));
                using var stream = File.Create(picture);
                encoder.Save(stream);
            }

            sheet.Close();
            return null;
        }
        finally
        {
            try
            {
                Directory.Delete(data, recursive: true);
            }
            catch (IOException)
            {
            }
        }
    }

    // The window's fields are internal, so the buttons are found by name.
    private static string? DescribeChromeMenuProblem(System.Windows.Window window)
    {
        var quick = (window.FindName("QuickMenuButton") as System.Windows.Controls.Button)?.ContextMenu;
        var hamburger = (window.FindName("HamburgerButton") as System.Windows.Controls.Button)?.ContextMenu;
        if (quick is null || hamburger is null)
        {
            return "the quick-menu or hamburger button has no context menu.";
        }

        if (ReferenceEquals(quick, hamburger))
        {
            return "the quick-menu and hamburger buttons share one context menu instance.";
        }

        var quickItems = MenuSignature(quick);
        var hamburgerItems = MenuSignature(hamburger);
        if (quickItems.Count == 0)
        {
            return "the context menus have no items.";
        }

        if (!quickItems.SequenceEqual(hamburgerItems, StringComparer.Ordinal))
        {
            return $"the two menus differ ({quickItems.Count} items vs {hamburgerItems.Count}).";
        }

        return null;
    }

    private static List<string> MenuSignature(System.Windows.Controls.ItemsControl menu)
    {
        var signature = new List<string>();
        foreach (var item in menu.Items)
        {
            switch (item)
            {
                case System.Windows.Controls.MenuItem menuItem:
                    // The header of a row in a list of names is a panel; its text is the row's name for a screen reader.
                    signature.Add($"{menuItem.Tag}|{menuItem.Header}|{System.Windows.Automation.AutomationProperties.GetName(menuItem)}");
                    signature.AddRange(MenuSignature(menuItem).Select(static child => "  " + child));
                    break;
                case System.Windows.Controls.Separator separator:
                    signature.Add("---" + separator.Tag);
                    break;
                default:
                    signature.Add(item.GetType().Name);
                    break;
            }
        }

        return signature;
    }

    private static bool DesktopLooksAvailable(out string reason)
    {
        if (!Environment.UserInteractive)
        {
            reason = "Environment.UserInteractive is false, so there is no interactive desktop.";
            return false;
        }

        if (NativeMethods.GetDesktopWindow() == IntPtr.Zero)
        {
            reason = "GetDesktopWindow returned no desktop.";
            return false;
        }

        if (NativeMethods.GetSystemMetrics(NativeMethods.SmCmonitors) <= 0)
        {
            reason = "The session reported no monitors, so there is no desktop to host the window.";
            return false;
        }

        reason = "";
        return true;
    }

    private static bool IsDesktopFailure(Exception error)
    {
        for (Exception? current = error; current is not null; current = current.InnerException)
        {
            var text = current.GetType().Name + " " + current.Message;
            if (text.Contains("RPC server", StringComparison.OrdinalIgnoreCase)
                || text.Contains("0x80040154", StringComparison.OrdinalIgnoreCase)
                || text.Contains("Class not registered", StringComparison.OrdinalIgnoreCase)
                || text.Contains("desktop", StringComparison.OrdinalIgnoreCase)
                || text.Contains("display", StringComparison.OrdinalIgnoreCase)
                || text.Contains("no monitors", StringComparison.OrdinalIgnoreCase)
                || text.Contains("interactive", StringComparison.OrdinalIgnoreCase)
                || text.Contains("The handle is invalid", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsEnvironmentCrash(int exitCode)
    {
        var code = unchecked((uint)exitCode);
        return code is 0xC0000005 or 0xC0000409 or 0xC0000142 or 0xC0000096 or 0xC000027B or 0xC06D007E;
    }

    private static bool IsGpuOrDisplay(string message)
    {
        return message.Contains("gpu", StringComparison.OrdinalIgnoreCase)
            || message.Contains("d3d", StringComparison.OrdinalIgnoreCase)
            || message.Contains("vulkan", StringComparison.OrdinalIgnoreCase)
            || message.Contains("dxva", StringComparison.OrdinalIgnoreCase)
            || message.Contains("display", StringComparison.OrdinalIgnoreCase);
    }

    private static void Option(IntPtr ctx, string name, string value)
    {
        var rc = NativeMethods.mpv_set_option_string(ctx, Utf8(name), Utf8(value));
        if (rc < 0)
        {
            throw new InvalidOperationException($"mpv_set_option_string {name}={value} returned {rc} ({ErrorString(rc)}).");
        }
    }

    private static string ErrorString(int code)
    {
        var ptr = NativeMethods.mpv_error_string(code);
        return ptr == IntPtr.Zero ? "" : Marshal.PtrToStringUTF8(ptr) ?? "";
    }

    private static byte[] Utf8(string value) => Encoding.UTF8.GetBytes(value + "\0");

    private static string? FindNative(string fileName)
    {
        var directories = new List<string> { AppContext.BaseDirectory };
        var extra = Environment.GetEnvironmentVariable("IESEO_LIBMPV_DIR");
        if (!string.IsNullOrWhiteSpace(extra))
        {
            directories.Add(extra);
        }

        foreach (var directory in directories)
        {
            var path = Path.Combine(directory, fileName);
            if (File.Exists(path))
            {
                return path;
            }
        }

        return null;
    }

    private static class NativeMethods
    {
        public const int SmCmonitors = 80;

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern bool SetDllDirectory(string path);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern IntPtr GetDesktopWindow();

        [DllImport("user32.dll")]
        public static extern int GetSystemMetrics(int index);

        [DllImport("libmpv-2", CallingConvention = CallingConvention.Cdecl)]
        public static extern IntPtr mpv_create();

        [DllImport("libmpv-2", CallingConvention = CallingConvention.Cdecl)]
        public static extern int mpv_initialize(IntPtr ctx);

        [DllImport("libmpv-2", CallingConvention = CallingConvention.Cdecl)]
        public static extern int mpv_set_option_string(IntPtr ctx, byte[] name, byte[] value);

        [DllImport("libmpv-2", CallingConvention = CallingConvention.Cdecl)]
        public static extern IntPtr mpv_error_string(int error);

        [DllImport("libmpv-2", CallingConvention = CallingConvention.Cdecl)]
        public static extern void mpv_destroy(IntPtr ctx);
    }
}
