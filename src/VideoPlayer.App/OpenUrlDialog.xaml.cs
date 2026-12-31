using System.Windows;
using System.Windows.Controls;
using VideoPlayer.Core.Playback;
using VideoPlayer.Core.Shell;

namespace VideoPlayer.App;

public partial class OpenUrlDialog : Window
{
    private readonly OpenUrlDialogState _state = new();

    public OpenUrlDialog()
    {
        InitializeComponent();
        Title = UiCopy.OpenUrl;
        Loaded += (_, _) =>
        {
            SyncOpenButton();
            UrlBox.Focus();
        };
        SyncOpenButton();
    }

    public OpenUrlDialogState State => _state;

    public string Url => OpenUrlRules.Completed(UrlBox.Text);

    private void UrlBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        Placeholder.Visibility = string.IsNullOrEmpty(UrlBox.Text)
            ? Visibility.Visible
            : Visibility.Collapsed;
        _state.SetText(UrlBox.Text);
        SyncOpenButton();
    }

    private void SyncOpenButton()
    {
        OpenButton.IsEnabled = _state.CanOpen;
        // The keyboard stays in the field, so the reason why 열기 is grey is read out when it appears; the example is not.
        var news = _state.Hint != _state.Example && HintText.Text != _state.Hint;
        HintText.Text = _state.Hint;
        if (news)
        {
            MainWindow.Announce(HintText);
        }
    }

    private void Open_Click(object sender, RoutedEventArgs e)
    {
        if (!_state.CanOpen)
        {
            return;
        }

        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
        => DialogResult = false;
}
