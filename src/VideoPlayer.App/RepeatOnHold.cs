using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace VideoPlayer.App;

/// <summary>
/// Repeats a stepper button's action while the mouse button stays down. The button's own Click
/// still handles a single press and the keyboard; a press that repeated swallows its trailing Click.
/// </summary>
internal sealed class RepeatOnHold
{
    private static readonly TimeSpan Delay = TimeSpan.FromMilliseconds(400);
    private static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(70);

    private readonly Action _step;
    private readonly DispatcherTimer _timer = new();
    private bool _repeated;

    private RepeatOnHold(Action step)
    {
        _step = step;
        _timer.Tick += (_, _) =>
        {
            _timer.Interval = Interval;
            _repeated = true;
            _step();
        };
    }

    public static RepeatOnHold Attach(Button button, Action step)
    {
        var hold = new RepeatOnHold(step);
        button.PreviewMouseLeftButtonDown += (_, _) => hold.Begin();
        button.PreviewMouseLeftButtonUp += (_, _) => hold._timer.Stop();
        button.MouseLeave += (_, _) =>
        {
            hold._timer.Stop();
            hold._repeated = false;
        };
        button.LostMouseCapture += (_, _) => hold._timer.Stop();
        button.IsEnabledChanged += (_, _) => hold._timer.Stop();
        return hold;
    }

    /// <summary>True when the Click that follows a repeating press must be ignored.</summary>
    public bool ConsumeClick()
    {
        var swallow = _repeated;
        _repeated = false;
        return swallow;
    }

    private void Begin()
    {
        _repeated = false;
        _timer.Interval = Delay;
        _timer.Start();
    }
}
