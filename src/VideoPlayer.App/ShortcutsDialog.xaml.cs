using System.Windows;
using System.Windows.Input;
using VideoPlayer.Core.Shell;

namespace VideoPlayer.App;

public partial class ShortcutsDialog : Window
{
    public ShortcutsDialog()
    {
        InitializeComponent();
        Title = UiCopy.ShortcutsTitle;
        TitleText.Text = UiCopy.ShortcutsTitle;
        VersionText.Text = AppVersion.Of(typeof(ShortcutsDialog).Assembly);
        MenuHintText.Text = UiCopy.FullMenuHint;
        ShortcutList.ItemsSource = ShortcutGuide.Entries;
        Loaded += (_, _) => CloseButton.Focus();
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        e.Handled = true;
        switch (e.Key)
        {
            case Key.Escape or Key.F1:
                Close();
                break;
            // On a low screen the list is longer than the window. Nothing in it takes the focus, so these keys scroll it from 닫기.
            case Key.Up:
                ShortcutScroll.LineUp();
                break;
            case Key.Down:
                ShortcutScroll.LineDown();
                break;
            case Key.PageUp:
                ShortcutScroll.PageUp();
                break;
            case Key.PageDown:
                ShortcutScroll.PageDown();
                break;
            case Key.Home:
                ShortcutScroll.ScrollToHome();
                break;
            case Key.End:
                ShortcutScroll.ScrollToEnd();
                break;
            default:
                e.Handled = false;
                break;
        }
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
