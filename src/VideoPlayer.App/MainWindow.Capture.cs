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
    private void ApplyCaptureChrome()
    {
        var sheet = _session.Shell.Capture;
        CaptureSheetTitle.Text = sheet.Title;
        CaptureSheet.Visibility = sheet.Open ? Visibility.Visible : Visibility.Collapsed;
        CaptureCountText.Text = sheet.Count.ToString();
        CaptureIntervalText.Text = sheet.IntervalText;
        CaptureFolderText.Text = sheet.FolderLabel;
        CaptureFolderText.ToolTip = sheet.FolderPath;
        var intervalIdle = sheet.Count <= 1;
        CaptureIntervalRow.IsEnabled = !intervalIdle;
        CaptureIntervalRow.Opacity = intervalIdle ? 0.45 : 1;
        CaptureIntervalRow.ToolTip = intervalIdle ? UiCopy.CaptureIntervalIdle : null;
        DimAtLimit(CaptureCountMinusButton, sheet.Count <= StillFrameCapture.MinCount);
        DimAtLimit(CaptureCountPlusButton, sheet.Count >= StillFrameCapture.MaxCount);
        DimAtLimit(CaptureIntervalMinusButton, !intervalIdle && sheet.IntervalFrames <= StillFrameCapture.MinInterval);
        DimAtLimit(CaptureIntervalPlusButton, !intervalIdle && sheet.IntervalFrames >= StillFrameCapture.MaxInterval);
        foreach (var (chip, format) in new[] { (FormatPng, CaptureFormat.Png), (FormatJpg, CaptureFormat.Jpg), (FormatWebp, CaptureFormat.Webp) })
        {
            StyleChip(chip, UiCopy.Choice(CaptureFormats.SpokenName(format), sheet.Format == format), sheet.Format == format);
        }

        foreach (var (chip, unit) in new[] { (CaptureUnitFrames, CaptureIntervalUnit.Frames), (CaptureUnitSeconds, CaptureIntervalUnit.Seconds) })
        {
            StyleChip(chip, UiCopy.Choice(CaptureSheetState.SpokenName(unit), sheet.Unit == unit), sheet.Unit == unit);
        }

        var banner = _session.Shell.CaptureBanner;
        CaptureBanner.Visibility = banner.Visible ? Visibility.Visible : Visibility.Collapsed;
        if (banner.Visible && WholeWordsLine.Sentence(CaptureBannerText) != banner.Text)
        {
            _captureBannerSince = DateTimeOffset.UtcNow;
        }

        CaptureBannerFolderButton.Visibility = banner.HasFolderLink ? Visibility.Visible : Visibility.Collapsed;
        Say(CaptureBannerText, banner.Text);
        CaptureBanner.IsHitTestVisible = banner.HasFolderLink;
        CaptureBanner.Background = banner.Kind == CaptureBannerKind.Failure
            ? Tokens.Brush("SkinADangerOverlayBrush")
            : Tokens.Brush("SkinAOverlayBrush");
    }

    /// <summary>A − or + with nothing left to do looks it. It stays enabled: a button that goes grey under the keyboard loses it.</summary>
    private static void DimAtLimit(Button stepper, bool atLimit) => stepper.Opacity = atLimit ? 0.4 : 1;

    /// <summary>One look for the options of every sheet: the chosen one is filled with the accent, the others keep the thin outline of their style.</summary>
    private static void StyleChip(Button chip, string spokenName, bool chosen)
    {
        System.Windows.Automation.AutomationProperties.SetName(chip, spokenName);
        if (!chosen)
        {
            chip.ClearValue(BackgroundProperty);
            chip.ClearValue(BorderBrushProperty);
            chip.ClearValue(ForegroundProperty);
            return;
        }

        chip.Background = Tokens.Brush("CaptureAccentBrush");
        chip.BorderBrush = Tokens.Brush("CaptureAccentBrush");
        // On the silver fill the label has to be dark.
        chip.Foreground = Tokens.Brush("CaptureOnAccentBrush");
    }

    private void CaptureMenu_Click(object sender, RoutedEventArgs e) => OpenCaptureSheet();

    private void OpenCaptureSheet()
    {
        if (!_session.CanCapture)
        {
            ShowUnavailable("캡처", "capture");
            return;
        }

        ShowMainPage();
        _session.OpenCaptureSheet();
        RefreshShell();
    }

    private void CaptureCancel_Click(object sender, RoutedEventArgs e)
    {
        _session.CloseCaptureSheet();
        RefreshShell();
    }

    private DateTimeOffset _captureBannerSince;

    private DateTimeOffset _clipBannerSince;
    private string _clipBannerSeen = "";

    private void ExpireBanners()
    {
        ExpireSeenBanners();

        // The notice had its moment, or opening another video cleared the banner: the job that still runs says again what it is doing.
        if (!_session.Shell.ClipBanner.Visible && RunningJobText is { } job)
        {
            ShowSummaryBanner(ClipBannerKind.Info, job);
        }
    }

    private void ExpireSeenBanners()
    {
        // Behind another app the popup is closed: a result that nobody could see yet keeps its whole time.
        if (!OverlayTopPopup.IsOpen)
        {
            _captureBannerSince = _clipBannerSince = DateTimeOffset.UtcNow;
            return;
        }

        var capture = _session.Shell.CaptureBanner;
        var captureLife = capture.HasFolderLink ? 10 : capture.Kind == CaptureBannerKind.Failure ? 8 : NoticeText.ReadingSeconds(capture.Text);
        if (capture.Visible
            && !_session.IsCapturing
            && !CaptureBanner.IsMouseOver
            && !CaptureBanner.IsKeyboardFocusWithin
            && DateTimeOffset.UtcNow - _captureBannerSince > TimeSpan.FromSeconds(captureLife))
        {
            _session.DismissCaptureBanner();
            ApplyCaptureChrome();
        }

        var clip = _session.Shell.ClipBanner;
        if (clip.Visible && _clipBannerSeen != clip.Text)
        {
            _clipBannerSeen = clip.Text;
            _clipBannerSince = DateTimeOffset.UtcNow;
        }

        var clipLife = clip.HasFolderLink ? 10 : clip.Kind == ClipBannerKind.Failure ? 8 : NoticeText.ReadingSeconds(clip.Text);
        if (clip.Visible
            && clip.Text != RunningJobText
            && !ClipBanner.IsMouseOver
            && !ClipBanner.IsKeyboardFocusWithin
            && DateTimeOffset.UtcNow - _clipBannerSince > TimeSpan.FromSeconds(clipLife))
        {
            clip.Clear();
            _clipBannerSeen = "";
            RefreshClipChrome();
        }
    }

    private void CaptureBannerFolder_Click(object sender, RoutedEventArgs e)
        => OpenOutputFolder(_session.Shell.CaptureBanner.FolderPath);

    private void ClipBannerFolder_Click(object sender, RoutedEventArgs e)
        => OpenOutputFolder(_session.Shell.ClipBanner.FolderPath);

    private static void OpenOutputFolder(string? folder)
    {
        if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
        {
            return;
        }

        try
        {
            var info = new System.Diagnostics.ProcessStartInfo("explorer.exe") { UseShellExecute = false };
            info.ArgumentList.Add(folder);
            System.Diagnostics.Process.Start(info);
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
        }
    }

    private RepeatOnHold? _captureCountMinusHold, _captureCountPlusHold, _captureIntervalMinusHold, _captureIntervalPlusHold;
    private RepeatOnHold? _clipFpsMinusHold, _clipFpsPlusHold, _jumpMinusHold, _jumpPlusHold;

    private void AttachStepperRepeat()
    {
        _captureCountMinusHold = RepeatOnHold.Attach(CaptureCountMinusButton, () => { _session.NudgeCaptureCount(-1); RefreshShell(); });
        _captureCountPlusHold = RepeatOnHold.Attach(CaptureCountPlusButton, () => { _session.NudgeCaptureCount(1); RefreshShell(); });
        _captureIntervalMinusHold = RepeatOnHold.Attach(CaptureIntervalMinusButton, () => { _session.NudgeCaptureInterval(-1); RefreshShell(); });
        _captureIntervalPlusHold = RepeatOnHold.Attach(CaptureIntervalPlusButton, () => { _session.NudgeCaptureInterval(1); RefreshShell(); });
        _clipFpsMinusHold = RepeatOnHold.Attach(ClipFpsMinus, () => { _session.NudgeClipFps(-1); RefreshShell(); });
        _clipFpsPlusHold = RepeatOnHold.Attach(ClipFpsPlus, () => { _session.NudgeClipFps(+1); RefreshShell(); });
        _jumpMinusHold = RepeatOnHold.Attach(JumpSecondsMinusButton, () => { _session.NudgeJumpSecondsDraft(-1); RefreshShell(); });
        _jumpPlusHold = RepeatOnHold.Attach(JumpSecondsPlusButton, () => { _session.NudgeJumpSecondsDraft(1); RefreshShell(); });
    }

    private bool CaptureSheetButtonFocused()
        => Keyboard.FocusedElement is System.Windows.Controls.Button button && button.IsDescendantOf(CaptureSheet);

    private async void CaptureStart_Click(object sender, RoutedEventArgs e)
    {
        if (_session.Shell.Capture.NeedsConfirm && !ConfirmDialog.Ask(this, string.Format(UiCopy.CaptureConfirm, _session.Shell.Capture.Count), UiCopy.CaptureConfirmYes))
        {
            return;
        }

        // The 시작 button had the keyboard and goes away with its sheet; without handing focus back, Esc would reach nothing.
        _session.CloseCaptureSheet();
        RefreshShell();
        Keyboard.ClearFocus();
        FocusStage();

        // The engine stays on this thread; giving way between frames keeps the window drawing and lets Esc stop the run.
        var worked = System.Diagnostics.Stopwatch.StartNew();
        await _session.RunStillCaptureAsync(async () =>
        {
            if (worked.ElapsedMilliseconds < 30)
            {
                return;
            }

            ApplyCaptureChrome();
            await Dispatcher.Yield(DispatcherPriority.Background);
            worked.Restart();
        });
        if (!_closing)
        {
            RefreshShell();
        }
    }

    private void CaptureCountMinus_Click(object sender, RoutedEventArgs e)
    {
        if (_captureCountMinusHold?.ConsumeClick() == true)
        {
            return;
        }

        _session.NudgeCaptureCount(-1);
        RefreshShell();
    }

    private void CaptureCountPlus_Click(object sender, RoutedEventArgs e)
    {
        if (_captureCountPlusHold?.ConsumeClick() == true)
        {
            return;
        }

        _session.NudgeCaptureCount(1);
        RefreshShell();
    }

    private void CaptureIntervalMinus_Click(object sender, RoutedEventArgs e)
    {
        if (_captureIntervalMinusHold?.ConsumeClick() == true)
        {
            return;
        }

        _session.NudgeCaptureInterval(-1);
        RefreshShell();
    }

    private void CaptureIntervalPlus_Click(object sender, RoutedEventArgs e)
    {
        if (_captureIntervalPlusHold?.ConsumeClick() == true)
        {
            return;
        }

        _session.NudgeCaptureInterval(1);
        RefreshShell();
    }

    private void CaptureFormat_Click(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.Button button && button.Tag is string tag)
        {
            _session.SetCaptureFormat(CaptureFormats.Parse(tag));
            RefreshShell();
        }
    }

    private void CaptureUnit_Click(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.Button { Tag: string tag } && Enum.TryParse<CaptureIntervalUnit>(tag, out var unit))
        {
            _session.Shell.Capture.ChosenUnit = unit;
            RefreshShell();
        }
    }

    private void CaptureChangeFolder_Click(object sender, RoutedEventArgs e)
    {
        using var dialog = new System.Windows.Forms.FolderBrowserDialog
        {
            Description = UiCopy.CaptureFolder,
            SelectedPath = Directory.Exists(_session.Shell.Capture.FolderPath)
                ? _session.Shell.Capture.FolderPath
                : StillFrameCapture.DefaultFolderPath()
        };
        if (dialog.ShowDialog(DialogOwner) == System.Windows.Forms.DialogResult.OK)
        {
            if (_session.SetCaptureFolder(dialog.SelectedPath))
            {
                RefreshShell();
            }
            else
            {
                ReportFailure(UiCopy.FolderRefused);
            }
        }
    }
}
