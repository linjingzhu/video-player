using System.Windows;
using System.Windows.Controls;
using ButtonBase = System.Windows.Controls.Primitives.ButtonBase;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace VideoPlayer.App;

// Where keyboard focus goes after a click, and how the sidebar is reached without a mouse.
public partial class MainWindow
{
    private bool _mouseDrivenChromeClick;

    private void InitializeFocusRules()
    {
        ReturnFocusAfterMouseOnGauge(SeekSlider);
        ReturnFocusAfterMouseOnGauge(VolumeSlider);
        RememberKeyboardInPopups();
        // Tunnelling mouse-down tells a mouse press from Space or Enter, which only raise Click on key-up.
        PreviewMouseLeftButtonDown += (_, e) =>
            _mouseDrivenChromeClick = e.OriginalSource is DependencyObject source && IsChromeButton(source);
        AddHandler(ButtonBase.ClickEvent, new RoutedEventHandler((_, e) =>
        {
            if (!_mouseDrivenChromeClick)
            {
                return;
            }

            _mouseDrivenChromeClick = false;
            // After the click has run, so a handler that opens something can still move focus itself.
            Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(FocusStage));
        }));
    }

    // A mouse click or drag on a gauge leaves focus on it, and then the arrow keys nudge the gauge instead of skipping.
    // After the mouse is released focus goes back to the player; a gauge reached with Tab keeps its focus.
    private void ReturnFocusAfterMouseOnGauge(UIElement gauge)
        => gauge.AddHandler(
            UIElement.PreviewMouseLeftButtonUpEvent,
            new MouseButtonEventHandler((_, _) => Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(FocusStage))),
            handledEventsToo: true);

    // A button of this window: the transport bar, the caption bar, the sidebar and the sheets over the picture. A chip or a stepper that kept the
    // focus would take the next Enter, which is meant to save or to start. Dialogs are windows of their own and keep their focus.
    private static bool IsChromeButton(DependencyObject source)
    {
        for (var node = source; node is not null; node = VisualTreeHelper.GetParent(node) ?? LogicalTreeHelper.GetParent(node))
        {
            if (node is ButtonBase)
            {
                return true;
            }
        }

        return false;
    }

    // The window itself takes focus, so Space and the other stage keys act on the player again. An open menu keeps it: this runs after the
    // click that opened the menu, and a menu that stays open only while it has focus closes the moment focus moves away.
    private void FocusStage()
    {
        if (!IsActive || QuickMenuPopup.IsOpen || SharedMenusAreOpen)
        {
            return;
        }

        Keyboard.Focus(this);
    }

    /// <summary>A popup that closes takes the keyboard focus inside it along; the element gets it back once its popup is open again, unless something else has it by then.</summary>
    private void FocusAgain(UIElement? element)
    {
        if (element is null)
        {
            return;
        }

        Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() =>
        {
            if (element.IsVisible && (Keyboard.FocusedElement is null || ReferenceEquals(Keyboard.FocusedElement, this)))
            {
                element.Focus();
            }
        }));
    }

    // The popups close when another window comes to the front, and the keyboard that was in one of them (the playlist, a sheet, the controller)
    // goes to nothing with it. Windows gives it back to the main window only, so the place in the popup is kept here.
    private UIElement? _keyboardLeft;

    private void RememberKeyboardInPopups()
    {
        AddHandler(Keyboard.LostKeyboardFocusEvent, new KeyboardFocusChangedEventHandler((_, e) =>
        {
            if (e.NewFocus is null && e.OldFocus is UIElement left)
            {
                _keyboardLeft = ReferenceEquals(PresentationSource.FromVisual(left), PresentationSource.FromVisual(this)) ? null : left;
            }
        }), handledEventsToo: true);
        // Back on something while the window is in front: whatever closed meanwhile was closed by the viewer.
        AddHandler(Keyboard.GotKeyboardFocusEvent, new KeyboardFocusChangedEventHandler((_, _) => _keyboardLeft = null), handledEventsToo: true);
    }

    /// <summary>The window is in front again and its popups are open: the keyboard goes back to where it was.</summary>
    private void TakeKeyboardBack()
    {
        var left = _keyboardLeft;
        _keyboardLeft = null;
        FocusAgain(left);
    }

    private void OpenSidebarWithFocus()
    {
        if (!_session.Shell.Sidebar.Open)
        {
            _session.ToggleSidebar();
        }

        RefreshShell();
        Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() =>
        {
            // A heading is a row that cannot be chosen; focus on it would be nowhere.
            var row = SidebarList.Items.OfType<ListBoxItem>().Skip(Math.Max(0, SidebarList.SelectedIndex)).FirstOrDefault(static item => item.IsEnabled);
            if (row is not null)
            {
                row.IsSelected = true;
            }

            if (row?.Focus() != true)
            {
                SidebarList.Focus();
            }
        }));
    }

    /// <summary>The list is rebuilt after a removal, which drops the keyboard; the row that took the place gets it, so Delete can go on.</summary>
    private void FocusSidebarRowNear(int index)
        => Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() =>
        {
            var rows = SidebarList.Items.OfType<ListBoxItem>().ToList();
            var row = rows.Skip(index).FirstOrDefault(item => item.IsEnabled) ?? rows.LastOrDefault(item => item.IsEnabled);
            if (row is null)
            {
                FocusStage();
                return;
            }

            row.IsSelected = true;
            row.Focus();
        }));

    private void CloseSidebarToStage()
    {
        if (_session.Shell.Sidebar.Open)
        {
            _session.ToggleSidebar();
        }

        RefreshShell();
        FocusStage();
    }
}
