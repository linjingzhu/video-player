using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using VideoPlayer.App.Clip;
using VideoPlayer.App.Playback;
using VideoPlayer.App.Projection;
using VideoPlayer.Core.Capture;
using VideoPlayer.Core.Clip;
using VideoPlayer.Core.Library;
using VideoPlayer.Core.Playback;
using VideoPlayer.Core.Shell;
using VideoPlayer.Core.Subtitles;
using Path = System.IO.Path;

namespace VideoPlayer.App;

public partial class MainWindow
{
    private void JumpSecondsMenu_Click(object sender, RoutedEventArgs e)
    {
        ShowMainPage();
        _session.OpenJumpSecondsSheet();
        RefreshShell();
    }

    private void JumpSecondsCancel_Click(object sender, RoutedEventArgs e)
    {
        _session.CloseJumpSecondsSheet();
        RefreshShell();
    }

    private void JumpSecondsConfirm_Click(object sender, RoutedEventArgs e)
    {
        _session.ConfirmJumpSeconds();
        RefreshShell();
    }

    private void JumpSecondsMinus_Click(object sender, RoutedEventArgs e)
    {
        _session.NudgeJumpSecondsDraft(-1);
        RefreshShell();
    }

    private void JumpSecondsPlus_Click(object sender, RoutedEventArgs e)
    {
        _session.NudgeJumpSecondsDraft(1);
        RefreshShell();
    }

    private void JumpSecondsOverlay_Click(object sender, MouseButtonEventArgs e)
    {
        if (!ReferenceEquals(e.OriginalSource, JumpSecondsOverlay))
        {
            return;
        }

        _session.CloseJumpSecondsSheet();
        RefreshShell();
    }

    private void JumpSecondsSheet_EatClick(object sender, MouseButtonEventArgs e)
        => e.Handled = true;

    private void ApplyJumpSecondsChrome()
    {
        var sheet = _session.Shell.Jump;
        JumpSecondsOverlay.Visibility = sheet.Open ? Visibility.Visible : Visibility.Collapsed;
        JumpSecondsValue.Text = sheet.ValueText;
        JumpPreviewQuick.Text = sheet.QuickMenuPreview;
        JumpPreviewOsd.Text = sheet.OsdPreview;
        JumpPreviewArrow.Text = sheet.ArrowPreview;
    }
}
