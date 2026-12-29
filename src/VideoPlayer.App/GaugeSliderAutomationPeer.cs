using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls.Primitives;

namespace VideoPlayer.App;

/// <summary>
/// A gauge for a screen reader: a slider whose value is the text the app keeps in ItemStatus (00:03:12 / 00:40:00, 80%), not the raw number.
/// Not a SliderAutomationPeer: for that one WPF reports every change of the number, four times a second while a video plays, and it cannot be stopped.
/// </summary>
internal sealed class GaugeSliderAutomationPeer(GaugeSlider owner) : FrameworkElementAutomationPeer(owner), IValueProvider, IRangeValueProvider
{
    private GaugeSlider Gauge => (GaugeSlider)Owner;

    public bool IsReadOnly => !IsEnabled();

    string IValueProvider.Value => AutomationProperties.GetItemStatus(Gauge);

    double IRangeValueProvider.Value => Gauge.Value;

    public double Minimum => Gauge.Minimum;

    public double Maximum => Gauge.Maximum;

    public double SmallChange => Gauge.SmallChange;

    public double LargeChange => Gauge.LargeChange;

    /// <summary>For when the person has set the gauge: a screen reader reads the new value if the gauge has the keyboard.</summary>
    public void RaiseValueChanged()
        => RaisePropertyChangedEvent(ValuePatternIdentifiers.ValueProperty, "", ((IValueProvider)this).Value);

    public override object GetPattern(PatternInterface patternInterface)
        => patternInterface is PatternInterface.Value or PatternInterface.RangeValue ? this : base.GetPattern(patternInterface);

    public void SetValue(string value) => SetValue(double.Parse(value, CultureInfo.InvariantCulture));

    public void SetValue(double value)
    {
        if (!IsEnabled())
        {
            throw new ElementNotEnabledException();
        }

        Gauge.SetCurrentValue(RangeBase.ValueProperty, Math.Clamp(value, Minimum, Maximum));
        // The playback follows the commit, as after a key or the mouse.
        Gauge.RaiseEvent(new RoutedEventArgs(GaugeSlider.ValueCommittedEvent, Gauge));
    }

    protected override string GetClassNameCore() => "Slider";

    protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Slider;

    // Every point of a gauge is another value, so there is none that only means "click it".
    protected override Point GetClickablePointCore() => new(double.NaN, double.NaN);
}
