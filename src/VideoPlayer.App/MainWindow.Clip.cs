using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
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
        if (ClipSheetOfRunningSave)
        {
            CancelClipSave();
            return;
        }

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

    private void RangeStart_Click(object sender, RoutedEventArgs e)
    {
        _session.SetInMark();
        RefreshShell();
    }

    private void RangeEnd_Click(object sender, RoutedEventArgs e)
    {
        _session.SetOutMark();
        RefreshShell();
    }

    private bool _clipSaving;
    private string? _clipSource;
    private bool _clipCancelled;
    private Task? _clipRun;

    /// <summary>
    /// The 구간 저장 sheet is open for the very video whose clip is being saved: there 취소 and Esc end the save.
    /// For another video they only close the sheet.
    /// </summary>
    private bool ClipSheetOfRunningSave
        => _clipSaving && _session.Shell.Clip.Open && _session.Current?.Path == _clipSource;

    private bool ClipSaveTakesEsc()
        => _clipSaving && (_session.Shell.ClipBanner.Text == UiCopy.ClipSaving || !(SummaryRunning || DownloadRunning));

    /// <summary>Ends ffmpeg; <see cref="ClipSave.Run"/> then deletes the unfinished file and the save reports itself as cancelled.</summary>
    private void CancelClipSave()
    {
        _clipCancelled = true;
        _clipRunner.Stop();
    }

    // ffmpeg runs on a worker thread so the window keeps repainting (a re-encode can take minutes).
    // The session is only touched on this thread: the job is taken before, the result handed back after.
    private async void ClipSave_Click(object sender, RoutedEventArgs e)
    {
        if (_clipSaving)
        {
            return;
        }

        var job = _session.PrepareClipSave(out _);
        if (job is null)
        {
            RefreshShell();
            return;
        }

        _clipSaving = true;
        _clipSource = job.SourcePath;
        _clipCancelled = false;
        // A stopped runner stays stopped, so the save after a cancelled one needs a new one.
        _clipRunner = new FfmpegClipRunner(_clipRunner.Executable);
        _session.Shell.ClipBanner.Show(ClipBannerKind.Info, UiCopy.ClipSaving);
        if (ClipSaveButton.IsKeyboardFocused)
        {
            // 저장 goes grey while the save runs; without handing focus back, Esc would reach nothing.
            Keyboard.ClearFocus();
            FocusStage();
        }

        RefreshShell();
        try
        {
            var runner = _clipRunner;
            var run = Task.Run(() => ClipSave.Run(job, runner));
            _clipRun = run;
            var result = await run;
            if (_closing)
            {
                return;
            }

            _session.FinishClipSave(job, result, _clipCancelled);
        }
        finally
        {
            _clipSaving = false;
        }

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
        if (dialog.ShowDialog(DialogOwner) == System.Windows.Forms.DialogResult.OK)
        {
            if (_session.SetClipFolder(dialog.SelectedPath))
            {
                RefreshShell();
            }
            else
            {
                ReportFailure(UiCopy.FolderRefused);
            }
        }
    }

    private bool ClipSheetButtonFocused()
        => Keyboard.FocusedElement is Button button && button.IsDescendantOf(ClipSheet);

    private void ClipSheet_EatClick(object sender, MouseButtonEventArgs e)
        => e.Handled = true;

    private void SeekHost_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        PlaceClipTicks();
        PlaceLoopBand();
        PlaceChapterMarks();
    }

    private void RefreshClipChrome()
    {
        var clip = _session.Shell.Clip;
        ClipOverlay.Visibility = clip.Open ? Visibility.Visible : Visibility.Collapsed;
        ClipStartText.Text = clip.StartText;
        ClipEndText.Text = clip.EndText;
        // From the two times as they are shown, or the length can be a second off what they say.
        ClipDurationText.Text = TransportState.Format(Math.Floor(clip.EndSeconds) - Math.Floor(clip.StartSeconds));
        ClipFpsText.Text = clip.FpsText;
        ClipFolderText.Text = clip.FolderLabel;
        ClipPreviewName.Text = clip.PreviewFileName;
        ClipSaveButton.IsEnabled = clip.CanSave && !_clipSaving;
        ClipSaveButton.ToolTip = _clipSaving ? UiCopy.ClipSaveBusy : clip.CanSave ? "구간 저장 (Enter)" : UiCopy.ClipSaveBlocked;
        ClipFolderBorder.ToolTip = clip.FolderPath;
        ClipMarkStartButton.IsEnabled = clip.CanMarkCurrent;
        ClipMarkEndButton.IsEnabled = clip.CanMarkCurrent;
        var mediaOpen = _session.Engine.IsOpen;
        RangeStartButton.IsEnabled = mediaOpen;
        RangeEndButton.IsEnabled = mediaOpen;
        LoopPlaybackButton.IsEnabled = mediaOpen;
        var accent = (Brush)FindResource("SeriesOnAccentBrush");
        var text = (Brush)FindResource("SeriesOnTextBrush");
        RangeStartLabel.Foreground = clip.InMark is not null ? accent : text;
        RangeEndLabel.Foreground = clip.OutMark is not null ? accent : text;
        RangeStartLabel.Text = clip.InMark is { } inMark ? $"{UiCopy.RangeLabelStart} {TransportState.Format(inMark)}" : UiCopy.RangeLabelStart;
        RangeEndLabel.Text = clip.OutMark is { } outMark ? $"{UiCopy.RangeLabelEnd} {TransportState.Format(outMark)}" : UiCopy.RangeLabelEnd;
        // On is a filled square with the arrows cut out, so the state does not hang on a shade of grey.
        LoopOnIcon.Visibility = _session.PlaybackLoopOn ? Visibility.Visible : Visibility.Collapsed;
        LoopOffIcon.Visibility = _session.PlaybackLoopOn ? Visibility.Collapsed : Visibility.Visible;
        System.Windows.Automation.AutomationProperties.SetItemStatus(LoopPlaybackButton, _session.PlaybackLoopOn ? "켜짐" : "꺼짐");
        System.Windows.Automation.AutomationProperties.SetItemStatus(
            RangeStartButton,
            clip.InMark is { } markedStart ? $"표시됨 {TransportState.Format(markedStart)}" : "표시 안 됨");
        System.Windows.Automation.AutomationProperties.SetItemStatus(
            RangeEndButton,
            clip.OutMark is { } markedEnd ? $"표시됨 {TransportState.Format(markedEnd)}" : "표시 안 됨");
        LoopPlaybackButton.ToolTip = _session.LoopMenuEnabled ? "구간 반복 (L)" : "반복 재생 (L)";
        System.Windows.Automation.AutomationProperties.SetName(
            LoopPlaybackButton,
            _session.LoopMenuEnabled ? "구간 반복" : "반복 재생");
        ClipFpsMinus.IsEnabled = clip.FpsEnabled;
        ClipFpsPlus.IsEnabled = clip.FpsEnabled;
        DimAtLimit(ClipFpsMinus, clip.FpsEnabled && clip.Fps is null);
        DimAtLimit(ClipFpsPlus, clip.FpsEnabled && clip.Fps >= ClipSave.MaxFps);
        ClipFpsRow.Opacity = clip.FpsEnabled ? 1 : 0.45;
        ClipPingPongToggle.IsEnabled = clip.PingPongEnabled;
        ClipPingPongRow.Opacity = clip.PingPongEnabled ? 1 : 0.45;
        ClipPingPongToggle.Content = clip.PingPongValue;
        StyleChip(ClipPingPongToggle, clip.PingPongSpokenName, clip.PingPongOn);
        ClipPaletteRow.Visibility = clip.PaletteNoticeVisible ? Visibility.Visible : Visibility.Collapsed;
        ClipEncodingHint.Visibility = clip.EncodingLockHintVisible ? Visibility.Visible : Visibility.Collapsed;
        ClipKeyframeNotice.Visibility = clip.KeyframeNoticeVisible ? Visibility.Visible : Visibility.Collapsed;
        ClipExactNotice.Visibility = clip.ExactNoticeVisible ? Visibility.Visible : Visibility.Collapsed;
        foreach (var (chip, format) in new[]
                 {
                     (ClipFormatCopy, ClipFormat.StreamCopy), (ClipFormatExact, ClipFormat.Exact), (ClipFormatWebp, ClipFormat.Webp), (ClipFormatGif, ClipFormat.Gif)
                 })
        {
            StyleChip(chip, UiCopy.Choice(ClipFormats.SpokenName(format), clip.Format == format), clip.Format == format);
        }

        var banner = _session.Shell.ClipBanner;
        ClipBanner.Visibility = banner.Visible ? Visibility.Visible : Visibility.Collapsed;
        ClipBannerFolderButton.Visibility = banner.HasFolderLink ? Visibility.Visible : Visibility.Collapsed;
        Say(ClipBannerText, banner.Text);
        ClipBanner.IsHitTestVisible = banner.HasFolderLink;
        ClipBanner.Background = Tokens.Brush(banner.Kind == ClipBannerKind.Failure ? "SkinADangerOverlayBrush" : "SkinAOverlayBrush");
        // The bar belongs to the job's own line, not to a notice (구간 시작…) that stands there for a moment.
        var percent = DownloadRunning && banner.Visible && banner.Text == _jobText ? _downloadPercent : null;
        ClipBannerProgress.Visibility = percent is null ? Visibility.Collapsed : Visibility.Visible;
        ClipBannerProgressDone.Width = new GridLength(percent ?? 0, GridUnitType.Star);
        ClipBannerProgressLeft.Width = new GridLength(100 - (percent ?? 0), GridUnitType.Star);
        PlaceClipTicks();
        PlaceLoopBand();
    }

    private void PlaceClipTicks()
    {
        var clip = _session.Shell.Clip;
        var duration = _session.Shell.Transport.Duration;
        PlaceTick(InTick, clip.ShowInTick, ClipSave.TickRatio(clip.InMark, duration));
        PlaceTick(OutTick, clip.ShowOutTick, ClipSave.TickRatio(clip.OutMark, duration));
    }

    private void PlaceLoopBand()
    {
        var clip = _session.Shell.Clip;
        var duration = _session.Shell.Transport.Duration;
        var show = LoopRange.ShowBand(_session.LoopEnabled, clip.InMark, clip.OutMark, sheetHandlesVisible: false);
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

}
