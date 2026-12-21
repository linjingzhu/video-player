using System.Windows.Automation.Peers;
using System.Windows.Controls.Primitives;

namespace VideoPlayer.App;

/// <summary>
/// The page-up / page-down buttons inside a slider track. They are an implementation detail of the slider, so a screen
/// reader should hear one slider with a value, not two extra unnamed buttons: the peer is left out of the control and content views.
/// </summary>
public sealed class SliderHelperButton : RepeatButton
{
    protected override AutomationPeer OnCreateAutomationPeer() => new HiddenPeer(this);

    private sealed class HiddenPeer(SliderHelperButton owner) : RepeatButtonAutomationPeer(owner)
    {
        protected override bool IsControlElementCore() => false;

        protected override bool IsContentElementCore() => false;
    }
}
