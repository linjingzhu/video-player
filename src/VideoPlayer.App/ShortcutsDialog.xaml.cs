using System.Windows;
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

    private void Window_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key is System.Windows.Input.Key.Escape or System.Windows.Input.Key.F1)
        {
            e.Handled = true;
            Close();
        }
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
