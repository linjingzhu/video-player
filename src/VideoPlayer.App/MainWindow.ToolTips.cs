using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace VideoPlayer.App;

/// <summary>
/// A tooltip goes down together with the popup its button stands in. Without a movement of the mouse WPF leaves it up, and a popup gets a new
/// window each time it opens: WPF then compared the pointer with the window that was gone, and every movement of the mouse failed
/// (Win32Exception 1400). The pointer resting on 재생, Alt+Tab away and back was enough.
/// </summary>
public partial class MainWindow
{
    private static UIElement? _toolTipOwner;

    static MainWindow()
        => EventManager.RegisterClassHandler(typeof(FrameworkElement), ToolTipService.ToolTipOpeningEvent,
            new ToolTipEventHandler((owner, _) => _toolTipOwner = owner as UIElement), handledEventsToo: true);

    private void InitToolTipsInPopups()
    {
        var isOpen = DependencyPropertyDescriptor.FromProperty(Popup.IsOpenProperty, typeof(Popup));
        foreach (var panel in VideoPanels())
        {
            var closing = panel;
            closing.Closed += (_, _) =>
            {
                if (closing.Child is { } child && HasToolTip(child))
                {
                    TakeDownToolTip();
                }
            };
        }

        foreach (var popup in DpiFollowPopups().Append(QuickMenuPopup))
        {
            isOpen.AddValueChanged(popup, (_, _) =>
            {
                if (!popup.IsOpen && popup.Child is { } child && HasToolTip(child))
                {
                    TakeDownToolTip();
                }
            });
        }
    }

    // One that is up, or one that still waits for its time: that one belongs to what is under the pointer or has the keyboard.
    private static bool HasToolTip(UIElement child)
        => child.IsMouseOver || child.IsKeyboardFocusWithin || (_toolTipOwner is { } owner && child.IsAncestorOf(owner));

    // WPF does it at every press of a mouse button and has no public call for it. This press reaches an element that is nowhere.
    private static void TakeDownToolTip()
        => InputManager.Current.ProcessInput(new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left)
        {
            RoutedEvent = Mouse.MouseDownEvent,
            Source = new UIElement()
        });
}
