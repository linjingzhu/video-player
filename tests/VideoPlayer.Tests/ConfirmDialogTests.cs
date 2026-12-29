using System.Text.RegularExpressions;

namespace VideoPlayer.Tests;

// Answers: does the player ask in its own window, with a button that says what happens, and does a question that takes something
// away start on 취소? Source text only; the picture tour opens the window and presses Enter.
public class ConfirmDialogTests
{
    [Fact]
    public void The_window_never_opens_the_message_box_of_windows()
        => Assert.DoesNotContain("MessageBox.Show", RepoSources.MainWindowCode(), StringComparison.Ordinal);

    [Fact]
    public void The_question_looks_like_the_other_dialogs_and_escape_says_no()
    {
        var xaml = RepoSources.Read(Path.Combine("src", "VideoPlayer.App", "ConfirmDialog.xaml"));
        Assert.Contains("Background=\"{StaticResource JumpSheetBrush}\" CornerRadius=\"8\" Padding=\"24,16\"", xaml, StringComparison.Ordinal);
        Assert.True(xaml.IndexOf("x:Name=\"ConfirmButton\"", StringComparison.Ordinal) < xaml.IndexOf("x:Name=\"CancelButton\"", StringComparison.Ordinal));
        Assert.Contains("x:Name=\"CancelButton\" Content=\"취소\" IsCancel=\"True\"", xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("IsDefault", xaml, StringComparison.Ordinal);
    }

    [Fact]
    public void Enter_alone_never_empties_the_list_or_starts_the_large_download()
    {
        var dialog = RepoSources.Read(Path.Combine("src", "VideoPlayer.App", "ConfirmDialog.xaml.cs"));
        Assert.Contains("ConfirmButton.IsDefault = !careful;", dialog, StringComparison.Ordinal);
        Assert.Contains("var first = careful ? CancelButton : ConfirmButton;", dialog, StringComparison.Ordinal);

        var code = RepoSources.MainWindowCode();
        Assert.Matches(new Regex(@"ConfirmDialog\.Ask\(this, UiCopy\.ClearPlaylistConfirm, [A-Za-z.]+, careful: true\)"), code);
        Assert.Matches(new Regex(@"SummaryCopy\.ModelDownloadYes,\s*careful: true"), code);
    }

    [Fact]
    public void A_text_box_has_a_dark_menu_in_korean_and_its_text_starts_where_its_hint_does()
    {
        var app = RepoSources.Read(Path.Combine("src", "VideoPlayer.App", "App.xaml"));
        Assert.Contains("<Setter Property=\"ContextMenu\" Value=\"{StaticResource TextBoxMenu}\"/>", app, StringComparison.Ordinal);
        foreach (var row in new[] { "잘라내기\" Command=\"ApplicationCommands.Cut", "복사\" Command=\"ApplicationCommands.Copy", "붙여넣기\" Command=\"ApplicationCommands.Paste", "모두 선택\" Command=\"ApplicationCommands.SelectAll" })
        {
            Assert.Contains("<MenuItem Header=\"" + row + "\"/>", app, StringComparison.Ordinal);
        }

        Assert.DoesNotContain("x:Name=\"PART_ContentHost\" Margin=", app, StringComparison.Ordinal);
    }
}
