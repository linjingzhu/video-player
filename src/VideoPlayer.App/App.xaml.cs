using System.IO;
using System.IO.Pipes;
using System.Windows;
using System.Windows.Threading;
using VideoPlayer.Core.Safety;
using VideoPlayer.Core.Shell;
using VideoPlayer.Core.Summary;

namespace VideoPlayer.App;

public partial class App : System.Windows.Application
{
    public const string MutexName = @"Local\Ieseo.SingleInstance";
    public const string PipeName = "Ieseo.HandOff";

    /// <summary>A second launch sends this instead of a path when it has nothing to open, so the running window still comes forward.</summary>
    internal const string ActivateRequest = "--activate";

    private Mutex? _mutex;
    private bool _ownsMutex;
    private MainWindow? _main;
    private int _reportingFailure;
    private readonly FailureRepeat _failures = new();

    public App()
    {
        DispatcherUnhandledException += OnDispatcherUnhandled;
        AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandled;
        TaskScheduler.UnobservedTaskException += OnUnobservedTask;
        InitializeComponent();
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        var createdNew = false;
        try
        {
            _mutex = new Mutex(true, SingleInstance.Scoped(MutexName), out createdNew);
        }
        catch (UnauthorizedAccessException)
        {
            // A player running elevated holds the name and does not let this one in.
        }

        _ownsMutex = createdNew;
        var args = Environment.GetCommandLineArgs().Skip(1).ToArray();

        if (!createdNew)
        {
            SingleInstance.SendToExisting(args.Select(SingleInstance.FromHere));
            Shutdown();
            return;
        }

        // Listening starts before the window is built, so a file opened during a slow start is not lost.
        _ = SingleInstance.ListenAsync(paths =>
            Dispatcher.BeginInvoke(
                _main is null ? DispatcherPriority.ApplicationIdle : DispatcherPriority.Normal,
                new Action(() => BringForwardAndOpen(paths))));

        ToolProcess.MakeRoom();
        ShutdownMode = ShutdownMode.OnMainWindowClose;
        _main = new MainWindow();
        MainWindow = _main;
        _main.Title = UiCopy.AppTitle;
        _main.Show();
        if (args.Length > 0)
        {
            _main.OpenFromCommandLine(args);
        }

        _main.OpenYouTubeListAtStartIfWanted(args.Length > 0);

        base.OnStartup(e);
    }

    private void BringForwardAndOpen(string[] paths)
    {
        if (_main is null)
        {
            return;
        }

        if (_main.WindowState == WindowState.Minimized)
        {
            _main.WindowState = WindowState.Normal;
        }

        _main.Activate();
        var toOpen = paths.Where(p => p != ActivateRequest).ToArray();
        if (toOpen.Length > 0)
        {
            _main.OpenFromCommandLine(toOpen);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        // A second launch never owned the mutex; releasing it would throw and write a crash entry on every double-click.
        if (_ownsMutex)
        {
            _mutex?.ReleaseMutex();
        }

        _mutex?.Dispose();
        base.OnExit(e);
    }

    private void OnDispatcherUnhandled(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        e.Handled = true;
        ReportFailure("Dispatcher", e.Exception, terminating: false);
    }

    private void OnDomainUnhandled(object? sender, UnhandledExceptionEventArgs e)
    {
        var exception = e.ExceptionObject as Exception;
        CrashLog.TryAppend(
            CrashLog.DefaultDirectory(),
            CrashLog.FormatEntry(DateTimeOffset.Now, "AppDomain", exception, e.IsTerminating));
    }

    private void OnUnobservedTask(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        e.SetObserved();
        ReportFailure("Task", e.Exception, terminating: false);
    }

    private void ReportFailure(string source, Exception exception, bool terminating)
    {
        if (Interlocked.Exchange(ref _reportingFailure, 1) == 1)
        {
            return;
        }

        try
        {
            if (!_failures.IsNews(exception, Environment.TickCount64))
            {
                return;
            }

            CrashLog.TryAppend(
                CrashLog.DefaultDirectory(),
                CrashLog.FormatEntry(DateTimeOffset.Now, source, exception, terminating));
            if (Dispatcher.HasShutdownStarted)
            {
                return;
            }

            Dispatcher.BeginInvoke(new Action(() => _main?.ReportFailure(CrashLog.BannerText)));
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or UnauthorizedAccessException)
        {
        }
        finally
        {
            Interlocked.Exchange(ref _reportingFailure, 0);
        }
    }
}

internal static class SingleInstance
{
    /// <summary>Instances that use different data folders (test runs) do not see each other; normal launches share one name.</summary>
    public static string Scoped(string name)
        => Environment.GetEnvironmentVariable(CrashLog.DataDirectoryVariable) is { Length: > 0 } dir
            ? name + "." + Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(dir)))[..12]
            : name;

    /// <summary>The pipe of this Windows session: another signed-in user has a player and a pipe of their own.</summary>
    private static string Pipe => Scoped(App.PipeName) + "." + System.Diagnostics.Process.GetCurrentProcess().SessionId;

    /// <summary>A file named relative to this process' folder, written out in full: the running window has another current folder.</summary>
    public static string FromHere(string argument)
    {
        try
        {
            return File.Exists(argument) || Directory.Exists(argument) ? Path.GetFullPath(argument) : argument;
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or IOException)
        {
            return argument;
        }
    }

    public static void SendToExisting(IEnumerable<string> paths)
    {
        try
        {
            using var client = new NamedPipeClientStream(".", Pipe, PipeDirection.Out, PipeOptions.CurrentUserOnly);
            client.Connect(5000);
            using var writer = new StreamWriter(client);
            var any = false;
            foreach (var path in paths)
            {
                writer.WriteLine(path);
                any = true;
            }

            if (!any)
            {
                writer.WriteLine(App.ActivateRequest);
            }
        }
        catch (IOException)
        {
            // Existing window could not accept the hand-off; this process is already exiting.
        }
        catch (TimeoutException)
        {
        }
        catch (UnauthorizedAccessException)
        {
            // The pipe belongs to another account or an elevated player: no path is sent there, and this process still exits.
        }
    }

    public static async Task ListenAsync(Action<string[]> onPaths)
    {
        while (true)
        {
            try
            {
                using var server = new NamedPipeServerStream(
                    Pipe, PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                await server.WaitForConnectionAsync().ConfigureAwait(false);
                using var reader = new StreamReader(server);
                var lines = new List<string>();
                string? line;
                while ((line = await reader.ReadLineAsync().ConfigureAwait(false)) is not null)
                {
                    if (!string.IsNullOrWhiteSpace(line))
                    {
                        lines.Add(line);
                    }
                }

                if (lines.Count > 0)
                {
                    onPaths(lines.ToArray());
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ObjectDisposedException)
            {
                await Task.Delay(400).ConfigureAwait(false);
            }
        }
    }
}
