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
    private void ClipSaveMenu_Click(object sender, RoutedEventArgs e)
    {
        if (_session.IsUrlSource)
        {
            return;
        }

        ShowMainPage();
        _session.OpenClipSheet();
        RefreshShell();
    }

    private void ClipCancel_Click(object sender, RoutedEventArgs e)
    {
        _session.CloseClipSheet();
        RefreshShell();
    }

    private void ClipMarkStart_Click(object sender, RoutedEventArgs e)
    {
        _session.SetInMark();
        RefreshShell();
    }

    private void ClipMarkEnd_Click(object sender, RoutedEventArgs e)
    {
        _session.SetOutMark();
        RefreshShell();
    }

    private void ClipSave_Click(object sender, RoutedEventArgs e)
    {
        _session.RunClipSave(_clipRunner);
        RefreshShell();
    }

    private void ClipFormat_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string tag })
        {
            return;
        }

        _session.SetClipFormat(ClipFormats.Parse(tag == "copy" ? "copy" : tag));
        RefreshShell();
    }

    private void ClipFpsMinus_Click(object sender, RoutedEventArgs e)
    {
        if (_clipFpsMinusHold?.ConsumeClick() == true)
        {
            return;
        }

        _session.NudgeClipFps(-1);
        RefreshShell();
    }

    private void ClipFpsPlus_Click(object sender, RoutedEventArgs e)
    {
        if (_clipFpsPlusHold?.ConsumeClick() == true)
        {
            return;
        }

        _session.NudgeClipFps(+1);
        RefreshShell();
    }

    private void ClipPingPong_Click(object sender, RoutedEventArgs e)
    {
        _session.SetClipPingPong(!_session.Shell.Clip.PingPong);
        RefreshShell();
    }

    private void ClipChangeFolder_Click(object sender, RoutedEventArgs e)
    {
        using var dialog = new System.Windows.Forms.FolderBrowserDialog
        {
            SelectedPath = _session.Shell.Clip.FolderPath
        };
        if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
        {
            _session.SetClipFolder(dialog.SelectedPath);
            RefreshShell();
        }
    }

    private bool ClipSheetButtonFocused()
        => Keyboard.FocusedElement is Button button && button.IsDescendantOf(ClipSheet);

    private void ClipOverlay_Click(object sender, MouseButtonEventArgs e)
    {
        _session.CloseClipSheet();
        RefreshShell();
        e.Handled = true;
    }

    private void ClipSheet_EatClick(object sender, MouseButtonEventArgs e)
        => e.Handled = true;

    private void SeekHost_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        PlaceClipTicks();
        PlaceClipHandles();
        PlaceLoopBand();
    }

    private void RefreshClipChrome()
    {
        var clip = _session.Shell.Clip;
        ClipOverlay.Visibility = clip.Open ? Visibility.Visible : Visibility.Collapsed;
        ClipStartText.Text = clip.StartText;
        ClipEndText.Text = clip.EndText;
        ClipDurationText.Text = clip.DurationText;
        ClipFpsText.Text = clip.FpsText;
        ClipFolderText.Text = clip.FolderLabel;
        ClipPreviewName.Text = clip.PreviewFileName;
        ClipSaveButton.IsEnabled = clip.CanSave;
        ClipSaveButton.ToolTip = clip.CanSave ? "구간 저장 (Enter)" : UiCopy.ClipSaveBlocked;
        ClipFolderBorder.ToolTip = clip.FolderPath;
        ClipMarkStartButton.IsEnabled = clip.CanMarkCurrent;
        ClipMarkEndButton.IsEnabled = clip.CanMarkCurrent;
        ClipFpsMinus.IsEnabled = clip.FpsEnabled;
        ClipFpsPlus.IsEnabled = clip.FpsEnabled;
        ClipFpsRow.Opacity = clip.FpsEnabled ? 1 : 0.45;
        ClipPingPongToggle.IsEnabled = clip.PingPongEnabled;
        ClipPingPongRow.Opacity = clip.PingPongEnabled ? 1 : 0.45;
        ClipPingPongToggle.Background = clip.PingPong && clip.PingPongEnabled
            ? (Brush)FindResource("ClipAccentBrush")
            : new SolidColorBrush(Color.FromRgb(0x1C, 0x1C, 0x1E));
        ClipPingPongToggle.Content = clip.PingPong && clip.PingPongEnabled ? "켬" : "끔";
        ClipPaletteRow.Visibility = clip.PaletteNoticeVisible ? Visibility.Visible : Visibility.Collapsed;
        ClipEncodingHint.Visibility = clip.EncodingLockHintVisible ? Visibility.Visible : Visibility.Collapsed;
        ClipKeyframeNotice.Visibility = clip.KeyframeNoticeVisible ? Visibility.Visible : Visibility.Collapsed;
        ApplyFormatButton(ClipFormatCopy, clip.Format == ClipFormat.StreamCopy);
        ApplyFormatButton(ClipFormatWebp, clip.Format == ClipFormat.Webp);
        ApplyFormatButton(ClipFormatGif, clip.Format == ClipFormat.Gif);
        var banner = _session.Shell.ClipBanner;
        ClipBanner.Visibility = banner.Visible ? Visibility.Visible : Visibility.Collapsed;
        ClipBannerText.Text = banner.Text;
        ClipBannerFolderButton.Visibility = banner.HasFolderLink ? Visibility.Visible : Visibility.Collapsed;
        ClipBanner.IsHitTestVisible = banner.HasFolderLink;
        PlaceClipTicks();
        PlaceClipHandles();
        PlaceLoopBand();
    }

    private static void ApplyFormatButton(Button button, bool selected)
    {
        button.BorderBrush = selected
            ? new SolidColorBrush(Color.FromRgb(0xFF, 0xFF, 0xFF))
            : new SolidColorBrush(Color.FromArgb(0x66, 0x22, 0x22, 0x22));
        button.Foreground = new SolidColorBrush(Color.FromRgb(0xFF, 0xFF, 0xFF));
    }

    private void PlaceClipTicks()
    {
        var clip = _session.Shell.Clip;
        var duration = _session.Shell.Transport.Duration;
        PlaceTick(InTick, clip.ShowInTick, ClipSave.TickRatio(clip.InMark, duration));
        PlaceTick(OutTick, clip.ShowOutTick, ClipSave.TickRatio(clip.OutMark, duration));
    }

    private void PlaceClipHandles()
    {
        var clip = _session.Shell.Clip;
        var duration = _session.Shell.Transport.Duration;
        PlaceHandle(StartHandle, clip.ShowStartHandle, ClipSave.TickRatio(clip.InMark, duration));
        PlaceHandle(EndHandle, clip.ShowEndHandle, ClipSave.TickRatio(clip.OutMark, duration));
    }

    private void PlaceLoopBand()
    {
        var clip = _session.Shell.Clip;
        var duration = _session.Shell.Transport.Duration;
        var handlesVisible = clip.ShowStartHandle || clip.ShowEndHandle;
        var show = LoopRange.ShowBand(_session.LoopEnabled, clip.InMark, clip.OutMark, handlesVisible);
        LoopBand.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        if (!show
            || SeekHost.ActualWidth <= 0
            || !LoopRange.TrySpan(clip.InMark, clip.OutMark, out var start, out var end))
        {
            return;
        }

        var left = ClipSave.HandleLeft(ClipSave.TickRatio(start, duration), SeekHost.ActualWidth, InTick.Width);
        var right = ClipSave.HandleLeft(ClipSave.TickRatio(end, duration), SeekHost.ActualWidth, OutTick.Width);
        System.Windows.Controls.Canvas.SetLeft(LoopBand, left);
        System.Windows.Controls.Canvas.SetTop(LoopBand, 0);
        LoopBand.Width = Math.Max(0, right - left);
        LoopBand.Height = MarkCanvas.ActualHeight > 0 ? MarkCanvas.ActualHeight : InTick.Height;
    }

    private void ClipHandle_DragDelta(object sender, DragDeltaEventArgs e)
    {
        _ = e;
        if (sender is not Thumb thumb)
        {
            return;
        }

        var handle = ReferenceEquals(thumb, StartHandle) ? ClipHandle.Start : ClipHandle.End;
        var duration = _session.Shell.Transport.Duration;
        var seconds = ClipSave.TimeFromSeekX(
            Mouse.GetPosition(SeekHost).X,
            SeekHost.ActualWidth,
            thumb.Width,
            duration);
        _session.MoveClipHandle(handle, seconds);
        RefreshClipChrome();
    }

    private void PlaceTick(FrameworkElement tick, bool show, double ratio)
    {
        tick.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        if (!show || SeekHost.ActualWidth <= 0)
        {
            return;
        }

        System.Windows.Controls.Canvas.SetLeft(tick, ClipSave.HandleLeft(ratio, SeekHost.ActualWidth, tick.Width));
        System.Windows.Controls.Canvas.SetTop(tick, Math.Max(0, (MarkCanvas.ActualHeight - tick.Height) / 2));
    }

    private void PlaceHandle(Thumb handle, bool show, double ratio)
    {
        handle.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        if (!show || SeekHost.ActualWidth <= 0)
        {
            return;
        }

        System.Windows.Controls.Canvas.SetLeft(handle, ClipSave.HandleLeft(ratio, SeekHost.ActualWidth, handle.Width));
        System.Windows.Controls.Canvas.SetTop(handle, Math.Max(0, (HandleCanvas.ActualHeight - handle.Height) / 2));
    }
}
