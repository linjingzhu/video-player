using System.Windows;
using System.Windows.Automation;

namespace VideoPlayer.App;

/// <summary>
/// The player's own question. The message box of Windows is light, speaks the language of Windows on its buttons and calls them
/// 확인 or 예; here the button says what will happen.
/// </summary>
public partial class ConfirmDialog : Window
{
    private ConfirmDialog(string text, string confirm, bool careful)
    {
        InitializeComponent();
        var cut = text.IndexOf("\n\n", StringComparison.Ordinal);
        Title = cut < 0 ? text : text[..cut];
        var detail = cut < 0 ? "" : text[(cut + 2)..];
        var room = Width - Sheet.Margin.Left - Sheet.Margin.Right - Sheet.Padding.Left - Sheet.Padding.Right - (Sheet.BorderThickness.Left * 2);
        WholeWordsLine.Show(QuestionText, Title, room);
        WholeWordsLine.Show(DetailText, detail, room);
        DetailText.Visibility = cut < 0 ? Visibility.Collapsed : Visibility.Visible;
        ConfirmButton.Content = confirm;
        ConfirmButton.IsDefault = !careful;
        var first = careful ? CancelButton : ConfirmButton;
        // A screen reader says the title and the focused button; what is lost or downloaded has to be heard too.
        AutomationProperties.SetHelpText(first, detail);
        Loaded += (_, _) => first.Focus();
    }

    /// <summary>
    /// Asks and waits. The first paragraph of <paramref name="text"/> is the question, the rest explains it. A
    /// <paramref name="careful"/> question is about something large or lasting, so Enter alone must not say yes: it starts on 취소.
    /// </summary>
    public static bool Ask(Window owner, string text, string confirm, bool careful = false)
        => new ConfirmDialog(text, confirm, careful) { Owner = owner }.ShowDialog() == true;

    private void Confirm_Click(object sender, RoutedEventArgs e) => DialogResult = true;
}
