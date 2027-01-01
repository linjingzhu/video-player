using VideoPlayer.Core.Library;
using VideoPlayer.Core.Playback;
using VideoPlayer.Core.Safety;

namespace VideoPlayer.Tests;

public class CrashResilienceTests
{
    [Fact]
    public void Crash_log_entry_names_the_source_and_exception()
    {
        var when = DateTimeOffset.Parse("2026-03-01T12:34:56.789+09:00");
        var entry = CrashLog.FormatEntry(when, "Dispatcher", new InvalidOperationException("boom"), terminating: false);

        Assert.Contains("2026-03-01 12:34:56.789+09:00 [Dispatcher]", entry, StringComparison.Ordinal);
        Assert.Contains("System.InvalidOperationException", entry, StringComparison.Ordinal);
        Assert.Contains("boom", entry, StringComparison.Ordinal);
        Assert.Contains("InvalidOperationException", entry, StringComparison.Ordinal);

        var fatal = CrashLog.FormatEntry(when, "AppDomain", null, terminating: true);
        Assert.Contains("terminating", fatal, StringComparison.Ordinal);
        Assert.Contains("(no exception)", fatal, StringComparison.Ordinal);
    }

    [Fact]
    public void Data_directory_variable_redirects_the_saved_state_folder()
    {
        var before = Environment.GetEnvironmentVariable(CrashLog.DataDirectoryVariable);
        try
        {
            Environment.SetEnvironmentVariable(CrashLog.DataDirectoryVariable, null);
            var normal = CrashLog.DefaultDirectory();
            Assert.EndsWith(CrashLog.FolderName, normal, StringComparison.Ordinal);

            var scratch = Path.Combine(Path.GetTempPath(), "ieseo-data-override");
            Environment.SetEnvironmentVariable(CrashLog.DataDirectoryVariable, scratch);
            Assert.Equal(scratch, CrashLog.DefaultDirectory());

            Environment.SetEnvironmentVariable(CrashLog.DataDirectoryVariable, "");
            Assert.Equal(normal, CrashLog.DefaultDirectory());
        }
        finally
        {
            Environment.SetEnvironmentVariable(CrashLog.DataDirectoryVariable, before);
        }
    }

    [Fact]
    public void Second_launch_does_not_release_a_mutex_it_never_owned()
    {
        // A second launch exits through OnExit; ReleaseMutex on a mutex it does not own throws and wrote a crash entry each time.
        var app = Source("App.xaml.cs");
        var release = app.IndexOf("ReleaseMutex()", StringComparison.Ordinal);
        Assert.True(release > 0);
        Assert.Contains("if (_ownsMutex)", app[..release], StringComparison.Ordinal);
        Assert.Contains("_ownsMutex = createdNew;", app, StringComparison.Ordinal);
    }

    [Fact]
    public void An_error_that_comes_back_at_once_is_told_once_in_a_while()
    {
        // Telling it refreshed the window, the refresh brought the next one: a window that hung for good.
        var failures = new FailureRepeat();
        var first = Thrown(() => throw new InvalidOperationException("at 10,20"));
        Assert.True(failures.IsNews(first, 1_000));
        Assert.False(failures.IsNews(first, 1_001));
        Assert.False(failures.IsNews(first, 1_000 + FailureRepeat.QuietMilliseconds - 1));
        Assert.True(failures.IsNews(first, 1_000 + FailureRepeat.QuietMilliseconds));

        // Another kind of error is news, also between two of the first; the first is still quiet then.
        Assert.True(failures.IsNews(new IOException("disk"), 12_000));
        Assert.False(failures.IsNews(first, 12_001));
        Assert.False(failures.IsNews(new IOException("another file"), 12_002));

        // A failed task brings its error in a wrapper. Two of them in a row need not be the same error.
        Assert.True(failures.IsNews(new AggregateException(new TimeoutException("a page")), 12_003));
        Assert.True(failures.IsNews(new AggregateException(new NotSupportedException("a picture")), 12_004));
        Assert.False(failures.IsNews(new AggregateException(new TimeoutException("another page")), 12_005));

        static Exception Thrown(Action action)
        {
            try
            {
                action();
            }
            catch (InvalidOperationException ex)
            {
                return ex;
            }

            throw new InvalidOperationException("nothing was thrown");
        }
    }

    [Fact]
    public void Repeated_errors_neither_fill_the_log_nor_refresh_the_window()
    {
        var app = Source("App.xaml.cs");
        var report = app[app.IndexOf("private void ReportFailure(string source", StringComparison.Ordinal)..];
        var news = report.IndexOf("_failures.IsNews(", StringComparison.Ordinal);
        Assert.InRange(news, 0, report.IndexOf("CrashLog.TryAppend(", StringComparison.Ordinal));
        Assert.InRange(news, 0, report.IndexOf("_main?.ReportFailure(", StringComparison.Ordinal));
    }

    [Fact]
    public void The_clock_of_the_window_goes_on_after_an_error_in_it()
    {
        // The picture tour lets one tick fail and looks whether the next ones come.
        var window = Source("MainWindow.xaml.cs");
        var clock = window[window.IndexOf("_timer.Tick += ", StringComparison.Ordinal)..];
        clock = clock[..clock.IndexOf("RefreshShell();", StringComparison.Ordinal)];
        var caught = clock.IndexOf("catch", StringComparison.Ordinal);
        Assert.InRange(clock.IndexOf("OnTick();", StringComparison.Ordinal), 0, caught);
        Assert.InRange(clock.IndexOf("_timer.Stop();", StringComparison.Ordinal), caught, clock.IndexOf("throw;", StringComparison.Ordinal));
    }

    [Fact]
    public void A_tooltip_goes_down_with_every_popup_of_the_window()
    {
        // WPF compared the pointer with the closed window of the popup, and every movement of the mouse failed.
        var xaml = Source("MainWindow.xaml");
        var panels = System.Text.RegularExpressions.Regex.Matches(xaml, "VideoPanel x:Name=\"(\\w+)\"").Select(match => match.Groups[1].Value).ToArray();
        var popups = System.Text.RegularExpressions.Regex.Matches(xaml, "<Popup x:Name=\"(\\w+)\"").Select(match => match.Groups[1].Value).ToArray();
        Assert.Equal(8, panels.Length);
        Assert.Equal(["QuickMenuPopup", "SidebarPopup"], popups.Order());
        var list = Source("MainWindow.Panels.cs");
        Assert.All(panels, name => Assert.Contains(name, list, StringComparison.Ordinal));
        var toolTips = Source("MainWindow.ToolTips.cs");
        Assert.Contains("foreach (var panel in VideoPanels())", toolTips, StringComparison.Ordinal);
        Assert.Contains("DpiFollowPopups().Append(QuickMenuPopup)", toolTips, StringComparison.Ordinal);
        Assert.Contains("InitToolTipsInPopups();", Source("MainWindow.FloatingChrome.cs"), StringComparison.Ordinal);
    }

    private static string Source(string file)
    {
        var dir = AppContext.BaseDirectory;
        while (dir is not null && !File.Exists(Path.Combine(dir, "VideoPlayer.sln")))
        {
            dir = Path.GetDirectoryName(dir);
        }

        Assert.NotNull(dir);
        return File.ReadAllText(Path.Combine(dir, "src", "VideoPlayer.App", file));
    }

    [Fact]
    public void Crash_log_appends_under_the_given_directory_and_survives_a_blocked_path()
    {
        using var workspace = new TempWorkspace();
        var entry = CrashLog.FormatEntry(DateTimeOffset.Parse("2026-03-01T00:00:00Z"), "Task", new IOException("disk"));
        Assert.True(CrashLog.TryAppend(workspace.Data, entry));

        var log = File.ReadAllText(Path.Combine(workspace.Data, CrashLog.FileName));
        Assert.Contains("disk", log, StringComparison.Ordinal);
        Assert.Contains("[Task]", log, StringComparison.Ordinal);
        Assert.Equal("문제가 생겼지만 계속 쓸 수 있습니다. 이상하면 앱을 껐다 켜 주세요.", CrashLog.BannerText);
        Assert.Equal("VideoPlayer", CrashLog.FolderName);

        var blocked = workspace.File("not-a-folder", [1]);
        Assert.False(CrashLog.TryAppend(Path.Combine(blocked, "logs"), entry));
    }

    [Fact]
    public void Volume_debounce_waits_out_a_wheel_burst_then_saves_the_last_level()
    {
        Assert.InRange(VolumePersist.Delay, TimeSpan.FromMilliseconds(250), TimeSpan.FromSeconds(2));

        using var workspace = new TempWorkspace();
        var session = new PlaybackSession(new FakeMediaEngine(), workspace.Data);
        session.SetVolume(0.40);
        session.SetSpeed(1.75);
        session.NudgeVolumeFromWheel(0.05);
        session.NudgeVolumeFromWheel(0.05);

        var settingsPath = Path.Combine(workspace.Data, AppSettings.FileName);
        Assert.False(File.Exists(settingsPath));
        session.Tick(DateTimeOffset.UtcNow - VolumePersist.Delay);
        Assert.False(File.Exists(settingsPath));

        session.Tick(DateTimeOffset.UtcNow + VolumePersist.Delay + TimeSpan.FromMilliseconds(50));
        Assert.True(File.Exists(settingsPath));
        var json = File.ReadAllText(settingsPath);
        Assert.DoesNotContain("speed", json, StringComparison.OrdinalIgnoreCase);
        var loaded = AppSettings.FromJson(json);
        Assert.Equal(0.50, loaded.Volume, 3);
        Assert.False(loaded.Muted);

        var reopened = new PlaybackSession(new FakeMediaEngine(), workspace.Data);
        Assert.Equal(0.50, reopened.Engine.Volume, 3);
        Assert.Equal(1.0, reopened.Speed);
        Assert.Equal(1.0, reopened.Engine.Speed);
    }

    [Fact]
    public void Muted_volume_is_saved_on_the_same_debounce_and_speed_stays_one()
    {
        using var workspace = new TempWorkspace();
        var session = new PlaybackSession(new FakeMediaEngine(), workspace.Data);
        session.SetVolume(0.70);
        session.ToggleMute();
        session.SetSpeed(2.0);
        session.Tick(DateTimeOffset.UtcNow + TimeSpan.FromSeconds(1));

        var reopened = new PlaybackSession(new FakeMediaEngine(), workspace.Data);
        Assert.True(reopened.Shell.Volume.Muted);
        Assert.Equal(0, reopened.Engine.Volume);
        Assert.Equal(0.70, reopened.Settings.Volume, 3);
        Assert.Equal(1.0, reopened.Speed);
    }

    [Fact]
    public void Persist_io_failure_does_not_throw()
    {
        using var workspace = new TempWorkspace();
        var blocker = workspace.File("blocked", [1]);
        var session = new PlaybackSession(new FakeMediaEngine(), Path.Combine(blocker, "data"));
        session.SetVolume(0.25);
        session.SetSpeed(1.5);
        session.RememberVolume();
        session.Tick(DateTimeOffset.UtcNow + TimeSpan.FromSeconds(1));

        Assert.Equal(0.25, session.Engine.Volume, 3);
        Assert.Equal(1.5, session.Speed);

        var tooLong = new string('a', 5000) + ".json";
        Assert.False(SessionFiles.TryWrite(workspace.Data, tooLong, "{}"));
        _ = SessionFiles.TryRead(Path.Combine(workspace.Data, new string('b', 5000)));
    }

    [Fact]
    public void Unreadable_resume_is_not_replaced_with_an_empty_store()
    {
        using var workspace = new TempWorkspace();
        var resumePath = Path.Combine(workspace.Data, "resume.json");
        File.WriteAllText(resumePath, "KEEP-ME");
        var missing = SessionFiles.TryRead(Path.Combine(workspace.Data, "absent.json"));
        Assert.True(missing.Readable);
        Assert.Null(missing.Text);

        PlaybackSession session;
        using (var hold = new FileStream(resumePath, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            var blocked = SessionFiles.TryRead(resumePath);
            Assert.False(blocked.Readable);
            session = new PlaybackSession(new FakeMediaEngine(), workspace.Data);
        }

        session.SetVolume(0.33);
        session.RememberVolume();
        Assert.Equal("KEEP-ME", File.ReadAllText(resumePath));
        Assert.Equal(1.0, session.Speed);
    }
}
