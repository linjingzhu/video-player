using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace VideoPlayer.App;

/// <summary>A slider whose entire track supports dragging without a visible handle.</summary>
public sealed class GaugeSlider : Slider
{
    public static readonly RoutedEvent ValueCommittedEvent = EventManager.RegisterRoutedEvent(
        nameof(ValueCommitted), RoutingStrategy.Bubble, typeof(RoutedEventHandler), typeof(GaugeSlider));

    private double _keyboardStartingValue;

    public GaugeSlider()
    {
        // Slider's native command bindings process navigation keys before instance handlers.
        AddHandler(KeyDownEvent, new System.Windows.Input.KeyEventHandler(CommitKeyboardValue), handledEventsToo: true);
    }

    public event RoutedEventHandler ValueCommitted
    {
        add => AddHandler(ValueCommittedEvent, value);
        remove => RemoveHandler(ValueCommittedEvent, value);
    }

    public bool IsPointerDragging { get; private set; }

    protected override AutomationPeer OnCreateAutomationPeer() => new GaugeSliderAutomationPeer(this);

    protected override void OnPreviewMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        Focus();
        if (CaptureMouse())
        {
            IsPointerDragging = true;
            UpdateFromPointer(e);
        }
        e.Handled = true;
    }

    protected override void OnPreviewMouseMove(MouseEventArgs e)
    {
        if (IsPointerDragging && IsMouseCaptured)
        {
            UpdateFromPointer(e);
            e.Handled = true;
        }
        base.OnPreviewMouseMove(e);
    }

    protected override void OnPreviewMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        if (IsPointerDragging)
        {
            UpdateFromPointer(e);
            IsPointerDragging = false;
            ReleaseMouseCapture();
            CommitValue();
            e.Handled = true;
        }
        base.OnPreviewMouseLeftButtonUp(e);
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        if (IsPointerDragging)
        {
            IsPointerDragging = false;
            CommitValue();
        }
        base.OnLostMouseCapture(e);
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        _keyboardStartingValue = Value;
        base.OnPreviewKeyDown(e);
    }

    private void CommitKeyboardValue(object sender, KeyEventArgs e)
    {
        if (e.Key is Key.Left or Key.Right or Key.Up or Key.Down
            or Key.Home or Key.End or Key.PageUp or Key.PageDown
            && Value != _keyboardStartingValue)
        {
            CommitValue();
        }
    }

    private void UpdateFromPointer(MouseEventArgs e)
    {
        if (GetTemplateChild("PART_Track") is not Track track)
        {
            return;
        }

        var value = track.ValueFromPoint(e.GetPosition(track));
        if (double.IsFinite(value))
        {
            SetCurrentValue(ValueProperty, Math.Clamp(value, Minimum, Maximum));
        }
    }

    private void CommitValue() => RaiseEvent(new RoutedEventArgs(ValueCommittedEvent, this));
}
