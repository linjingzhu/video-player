using System.Collections.Concurrent;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Threading;

namespace VideoPlayer.Smoke;

// The window has a clock of its own, four times a second: the time on the bar, the notices, the end of a video. Seen once in a tour: the video
// played on and all of that stood still for six seconds. A watch outside of the window's thread says when it happens and what the thread did instead.
internal static partial class ScreenProbe
{
    private const int ClockMayWait = 2_500;

    private static readonly ConcurrentQueue<(long At, string What)> Work = new();
    private static readonly ConcurrentDictionary<DispatcherOperation, (string What, long Since)> AtWork = new();
    // The longest the window waited for each question to mpv, in milliseconds.
    private static readonly ConcurrentDictionary<string, long> Waited = new();
    private static long _clockRan;
    private static bool _clockIsWatched = true;

    private static void WatchTheClock()
    {
        const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
        var clock = (DispatcherTimer)_window.GetType().GetField("_timer", Hidden)!.GetValue(_window)!;
        var action = typeof(DispatcherOperation).GetField("_method", Hidden)!;
        var argument = typeof(DispatcherOperation).GetField("_args", Hidden)!;
        var next = typeof(DispatcherTimer).GetField("_operation", Hidden)!;
        clock.Tick += (sender, e) => Interlocked.Exchange(ref _clockRan, Environment.TickCount64);
        _clockRan = Environment.TickCount64;

        var hooks = _window.Dispatcher.Hooks;
        hooks.OperationStarted += (sender, e) => AtWork[e.Operation] = (Name(e.Operation), Environment.TickCount64);
        hooks.OperationAborted += (sender, e) => AtWork.TryRemove(e.Operation, out var gone);
        hooks.OperationCompleted += (sender, e) =>
        {
            if (AtWork.TryRemove(e.Operation, out var done))
            {
                Remember(done.What);
            }
        };
        ComponentDispatcher.ThreadFilterMessage += (ref MSG message, ref bool handled) =>
        {
            var name = new char[60];
            Remember($"message 0x{message.message:X} to {new string(name, 0, GetClassNameW(message.hwnd, name, name.Length))}");
        };

        var asking = _window.GetType().Assembly.GetType("VideoPlayer.App.Playback.MpvNative", throwOnError: true)!
            .GetField("_asking", BindingFlags.Static | BindingFlags.NonPublic)!;
        new Thread(() =>
        {
            var told = 0;
            var asked = (What: "", Since: 0L);
            var looked = 0L;
            while (true)
            {
                Thread.Sleep(20);
                var now = Environment.TickCount64;
                var what = asking.GetValue(null) as string ?? "";
                if (what != asked.What)
                {
                    asked = (what, now);
                }
                else if (what.Length > 0)
                {
                    Waited.AddOrUpdate(what, now - asked.Since, (_, longest) => Math.Max(longest, now - asked.Since));
                }

                if (now - looked < 500)
                {
                    continue;
                }

                looked = now;
                var still = now - Interlocked.Read(ref _clockRan);
                if (still < ClockMayWait || !_clockIsWatched)
                {
                    told = 0;
                    continue;
                }

                if (told++ is 0 or 4)
                {
                    var second = Work.Where(entry => now - entry.At < 1_000).ToList();
                    var most = second.GroupBy(static entry => entry.What).OrderByDescending(static group => group.Count()).Take(12).Select(static group => $"{group.Count()}x {group.Key}");
                    var turn = next.GetValue(clock) as DispatcherOperation;
                    var text = $"the clock of the window stands still for {still / 1000.0:0.0} s: on {clock.IsEnabled}, next turn {turn?.Priority.ToString() ?? "none"}; "
                        + (what.Length > 0 ? $"it waits for mpv to answer '{what}' for {now - asked.Since} ms; " : "it waits for no answer of mpv; ")
                        + $"at work: {string.Join(", ", AtWork.Values.Select(item => $"{item.What} for {now - item.Since} ms"))}; in the last second {second.Count}: {string.Join(", ", most)}";
                    Console.WriteLine("         " + text);
                    if (told == 1)
                    {
                        Problems.Add(text);
                    }
                }
            }
        }) { IsBackground = true, Name = "watch" }.Start();

        string Name(DispatcherOperation operation)
        {
            var method = ((Delegate?)action.GetValue(operation))?.Method;
            var timer = argument.GetValue(operation) as DispatcherTimer;
            return $"{operation.Priority} {(ReferenceEquals(timer, clock) ? "the clock" : timer is null ? $"{method?.DeclaringType?.Name}.{method?.Name}" : $"a timer of {timer.Interval.TotalMilliseconds:0} ms")}";
        }

        static void Remember(string what)
        {
            Work.Enqueue((Environment.TickCount64, what));
            while (Work.Count > 20_000)
            {
                Work.TryDequeue(out var old);
            }
        }
    }

    private static void TellWaits()
        => Console.WriteLine("         the longest waits for mpv: " + string.Join(", ", Waited.OrderByDescending(static wait => wait.Value).Take(8).Select(static wait => $"{wait.Key} {wait.Value} ms")));

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassNameW(IntPtr window, [Out] char[] name, int size);
}
