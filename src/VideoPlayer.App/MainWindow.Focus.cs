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

    // A button of the main window's own chrome: the transport bar, caption bar and sidebar. Sheets and dialogs keep their focus.
    private bool IsChromeButton(DependencyObject source)
    {
        ButtonBase? button = null;
        for (var node = source; node is not null; node = VisualTreeHelper.GetParent(node) ?? LogicalTreeHelper.GetParent(node))
        {
            if (node is ButtonBase found && button is null)
            {
                button = found;
            }

            if (ReferenceEquals(node, ClipOverlay) || ReferenceEquals(node, CaptureSheet) || ReferenceEquals(node, JumpSecondsOverlay))
            {
                return false;
            }
        }

        return button is not null;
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

    private void OpenSidebarWithFocus()
    {
        if (!_session.Shell.Sidebar.Open)
        {
            _session.ToggleSidebar();
        }

        RefreshShell();
        Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() =>
        {
            // Headings and the hint of an empty list are rows that cannot be chosen; focus on one of them would be nowhere.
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
