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
        CaptureIntervalRow.Opacity = intervalIdle ? 0.45 : 1;
        CaptureIntervalRow.ToolTip = intervalIdle ? UiCopy.CaptureIntervalIdle : null;
        ApplyFormatSelection(sheet.Format);
        StyleFormat(CaptureUnitFrames, sheet.Unit == CaptureIntervalUnit.Frames);
        StyleFormat(CaptureUnitSeconds, sheet.Unit == CaptureIntervalUnit.Seconds);

        var banner = _session.Shell.CaptureBanner;
        CaptureBanner.Visibility = banner.Visible ? Visibility.Visible : Visibility.Collapsed;
        if (banner.Visible && CaptureBannerText.Text != banner.Text)
        {
            _captureBannerSince = DateTimeOffset.UtcNow;
        }

        CaptureBannerText.Text = banner.Text;
        CaptureBannerFolderButton.Visibility = banner.HasFolderLink ? Visibility.Visible : Visibility.Collapsed;
        CaptureBanner.IsHitTestVisible = banner.HasFolderLink;
        CaptureBanner.Background = banner.Kind == CaptureBannerKind.Failure
            ? Tokens.Brush("SkinADangerOverlayBrush")
            : Tokens.Brush("SkinAOverlayBrush");
    }

    private void ApplyFormatSelection(CaptureFormat format)
    {
        StyleFormat(FormatPng, format == CaptureFormat.Png);
        StyleFormat(FormatJpg, format == CaptureFormat.Jpg);
        StyleFormat(FormatWebp, format == CaptureFormat.Webp);
    }

    private static void StyleFormat(System.Windows.Controls.Button button, bool selected)
    {
        button.Background = selected
            ? (System.Windows.Media.Brush)System.Windows.Application.Current.FindResource("CaptureAccentBrush")
            : System.Windows.Media.Brushes.Transparent;
        button.Foreground = selected
            ? (System.Windows.Media.Brush)System.Windows.Application.Current.FindResource("CaptureOnAccentBrush")
            : (System.Windows.Media.Brush)System.Windows.Application.Current.FindResource("CaptureTextBrush");
        button.BorderThickness = selected ? new Thickness(0) : new Thickness(1);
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
            && !_clipSaving
            && !SummaryRunning
            && !DownloadRunning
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
    private RepeatOnHold? _clipFpsMinusHold, _clipFpsPlusHold;

    private void AttachStepperRepeat()
    {
        _captureCountMinusHold = RepeatOnHold.Attach(CaptureCountMinusButton, () => { _session.NudgeCaptureCount(-1); RefreshShell(); });
        _captureCountPlusHold = RepeatOnHold.Attach(CaptureCountPlusButton, () => { _session.NudgeCaptureCount(1); RefreshShell(); });
        _captureIntervalMinusHold = RepeatOnHold.Attach(CaptureIntervalMinusButton, () => { _session.NudgeCaptureInterval(-1); RefreshShell(); });
        _captureIntervalPlusHold = RepeatOnHold.Attach(CaptureIntervalPlusButton, () => { _session.NudgeCaptureInterval(1); RefreshShell(); });
        _clipFpsMinusHold = RepeatOnHold.Attach(ClipFpsMinus, () => { _session.NudgeClipFps(-1); RefreshShell(); });
        _clipFpsPlusHold = RepeatOnHold.Attach(ClipFpsPlus, () => { _session.NudgeClipFps(+1); RefreshShell(); });
    }

    private bool CaptureSheetButtonFocused()
        => Keyboard.FocusedElement is System.Windows.Controls.Button button && button.IsDescendantOf(CaptureSheet);

    private async void CaptureStart_Click(object sender, RoutedEventArgs e)
    {
        if (_session.Shell.Capture.NeedsConfirm)
        {
            var answer = MessageBox.Show(
                this,
                UiCopy.CaptureConfirm,
                UiCopy.Capture,
                MessageBoxButton.OKCancel,
                MessageBoxImage.None);
            if (answer != MessageBoxResult.OK)
            {
                return;
            }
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
            _session.SetCaptureFolder(dialog.SelectedPath);
            RefreshShell();
        }
    }
}
