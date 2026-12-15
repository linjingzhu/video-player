using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using VideoPlayer.Core.Playback;
using VideoPlayer.Core.Subtitles;
using ContextMenu = System.Windows.Controls.ContextMenu;
using Separator = System.Windows.Controls.Separator;

namespace VideoPlayer.App;

public partial class MainWindow
{
    private ContextMenu? _quickActionMenu;
    private Window? _quickCaptureWindow;
    private Panel? _quickCaptureParent;
    private int _quickCaptureIndex;
    private Thickness _quickCaptureMargin;
    private string _quickAspectRatio = "-1";

    private void ToggleQuickMenu()
    {
        if (QuickMenuPopup.IsOpen)
        {
            CloseQuickMenu();
            return;
        }

        CloseQuickMenu();
        ShowMainPage();
        QuickMenuPopup.IsOpen = true;
        RefreshQuickMenuState();
        QuickMenuPanelControl.Dispatcher.BeginInvoke(new Action(QuickMenuPanelControl.FocusFirstAction));
    }

    private void CloseQuickMenu()
    {
        QuickMenuPopup.IsOpen = false;
        if (_quickActionMenu is not null)
        {
            _quickActionMenu.IsOpen = false;
            _quickActionMenu = null;
        }
        _quickCaptureWindow?.Close();
        FocusStage();
    }

    private void RefreshQuickMenuState()
    {
        if (_quickCaptureWindow is not null && !_session.Shell.Capture.Open)
        {
            _quickCaptureWindow.Close();
        }
        if (!QuickMenuPopup.IsOpen) return;

        var hasMedia = _session.Current is not null && _engine.IsOpen;
        QuickMenuPanelControl.Width = Math.Min(708, Math.Max(280, PlayerRoot.ActualWidth - 16));
        QuickMenuPopup.HorizontalOffset = Math.Max(8, PlayerRoot.ActualWidth - QuickMenuPanelControl.Width - 8);
        QuickMenuPopup.VerticalOffset = CaptionBar.ActualHeight + 8 + (_captionInPopup ? FloatingGap : 0);
        QuickMenuPanelControl.SetMediaState(hasMedia, _session.CanCapture, EditableQuickSubtitlePath() is not null);
    }

    private void QuickMenuPanel_CloseRequested(object? sender, EventArgs e)
    {
        CloseQuickMenu();
        QuickMenuButton.Focus();
    }

    private void QuickMenuPanel_ActionRequested(object? sender, QuickMenuActionEventArgs e)
    {
        CloseQuickMenu();
        switch (e.Action)
        {
            case QuickMenuAction.OpenFile:
                OpenFile_Click(this, new RoutedEventArgs());
                break;
            case QuickMenuAction.SubtitleLanguage:
                ShowQuickSubtitleMenu();
                break;
            case QuickMenuAction.SubtitleEdit:
                EditQuickSubtitle();
                break;
            case QuickMenuAction.AspectRatio:
                ShowQuickAspectMenu();
                break;
            case QuickMenuAction.VideoAdjustment:
                ShowQuickAdjustmentMenu();
                break;
            case QuickMenuAction.Screenshot:
                ShowQuickCaptureWindow();
                break;
            case QuickMenuAction.Settings:
                ShowQuickSettingsMenu();
                break;
        }
    }

    private ContextMenu CreateQuickActionMenu()
    {
        var menu = new ContextMenu
        {
            PlacementTarget = QuickMenuButton,
            Placement = PlacementMode.Bottom,
            Background = new SolidColorBrush(Color.FromRgb(0x30, 0x31, 0x39)),
            Foreground = Brushes.White,
            MinWidth = 220,
            MaxHeight = Math.Max(160, SystemParameters.WorkArea.Height - 80)
        };
        _quickActionMenu = menu;
        return menu;
    }

    private static MenuItem QuickChoice(string label, Action action, bool? selected = null)
    {
        var item = new MenuItem
        {
            Header = label,
            Background = new SolidColorBrush(Color.FromRgb(0x30, 0x31, 0x39)),
            Foreground = Brushes.White,
            IsCheckable = selected.HasValue,
            IsChecked = selected ?? false
        };
        item.Click += (_, _) => action();
        return item;
    }

    private void ShowQuickSubtitleMenu()
    {
        if (_session.Current is null || !_engine.IsOpen) return;
        // Rebind through the session so newly added local tracks appear, without opening
        // the in-tree sheet beneath the native video HWND.
        _session.OpenSubtitleSheet();
        _session.CloseSubtitleSheet();
        var menu = CreateQuickActionMenu();
        AddQuickSubtitleGroup(menu, _session.Shell.Subtitles.PrimaryHeading,
            _session.Shell.Subtitles.PrimaryRows, secondary: false);
        AddQuickSubtitleGroup(menu, _session.Shell.Subtitles.SecondaryHeading,
            _session.Shell.Subtitles.SecondaryRows, secondary: true);
        if (_session.Shell.Subtitles.AvailablePaths.Count == 0 && _session.EmbeddedSubtitleTracks.Count == 0)
        {
            menu.Items.Add(new Separator());
            menu.Items.Add(new MenuItem { Header = "선택할 자막이 없습니다.", IsEnabled = false });
        }
        menu.IsOpen = true;
    }

    private void AddQuickSubtitleGroup(ContextMenu menu, string heading,
        IReadOnlyList<SubtitleTrackRow> rows, bool secondary)
    {
        var group = QuickChoice(heading, () => { });
        var selectedId = _engine.SelectedSubtitleTrack(secondary);
        var embeddedSelected = _session.EmbeddedSubtitleTracks.Any(track => track.Id == selectedId);
        foreach (var row in rows)
        {
            var selected = row.Selected && !embeddedSelected
                && (row.Path is not null || selectedId is null);
            group.Items.Add(QuickChoice(row.Label,
                () => SelectQuickSubtitleFile(row.Path, secondary), selected));
        }
        if (_session.EmbeddedSubtitleTracks.Count > 0)
        {
            group.Items.Add(new Separator());
            foreach (var track in _session.EmbeddedSubtitleTracks)
            {
                var description = string.Join(" · ", new[] { track.Language, track.Title }
                    .Where(value => !string.IsNullOrWhiteSpace(value)));
                if (description.Length == 0) description = "언어 정보 없음";
                group.Items.Add(QuickChoice($"내장 {track.Id}: {description}",
                    () => SelectQuickEmbeddedSubtitle(track.Id, secondary), selectedId == track.Id));
            }
        }
        menu.Items.Add(group);
    }

    private string? QuickSubtitlePath(bool secondary)
        => secondary ? _session.Shell.Subtitles.SecondaryPath : _session.Shell.Subtitles.PrimaryPath;

    private void SetQuickSessionSubtitle(string? path, bool secondary)
    {
        if (secondary) _session.SelectSecondarySubtitle(path);
        else _session.SelectPrimarySubtitle(path);
    }

    private void SelectQuickSubtitleFile(string? path, bool secondary)
    {
        if (path is not null && !File.Exists(path))
        {
            ReportFailure("자막 파일을 찾을 수 없습니다. 자막 목록을 다시 열어 주세요.");
            return;
        }
        var previousPath = QuickSubtitlePath(secondary);
        SetQuickSessionSubtitle(path, secondary);
        if (!_engine.SelectSubtitleFile(path, secondary))
        {
            SetQuickSessionSubtitle(previousPath, secondary);
            ReportFailure("자막을 변경할 수 없습니다.");
            return;
        }
        RefreshShell();
    }

    private void SelectQuickEmbeddedSubtitle(int id, bool secondary)
    {
        var previousPath = QuickSubtitlePath(secondary);
        SetQuickSessionSubtitle(null, secondary);
        if (!_engine.SelectSubtitleTrack(id, secondary))
        {
            SetQuickSessionSubtitle(previousPath, secondary);
            ReportFailure("내장 자막을 변경할 수 없습니다.");
            return;
        }
        RefreshShell();
    }

    private string? EditableQuickSubtitlePath()
    {
        var sheet = _session.Shell.Subtitles;
        var path = sheet.PrimaryPath ?? sheet.SecondaryPath;
        return path is not null && File.Exists(path) ? path : null;
    }

    private void EditQuickSubtitle()
    {
        try
        {
            if (EditableQuickSubtitlePath() is not { } path)
            {
                ReportFailure("편집할 로컬 자막 파일을 찾을 수 없습니다. 자막을 다시 선택해 주세요.");
                return;
            }
            var start = new ProcessStartInfo("notepad.exe") { UseShellExecute = false };
            start.ArgumentList.Add(path);
            Process.Start(start);
        }
        catch (Exception error) when (error is System.ComponentModel.Win32Exception or IOException or InvalidOperationException)
        {
            ReportFailure($"자막 편집기를 열 수 없습니다: {error.Message}");
        }
    }

    private void ShowQuickAspectMenu()
    {
        if (_session.Current is null || !_engine.IsOpen) return;
        var menu = CreateQuickActionMenu();
        foreach (var (label, ratio) in new[] { ("원본 비율", "-1"), ("16:9", "16:9"), ("4:3", "4:3") })
        {
            menu.Items.Add(QuickChoice(label, () =>
            {
                if (_engine.SetVideoAspect(ratio)) _quickAspectRatio = ratio;
                else ReportFailure("화면비율을 변경할 수 없습니다.");
            }, _quickAspectRatio == ratio));
        }
        menu.IsOpen = true;
    }

    private void AddQuickFitChoices(ContextMenu menu)
    {
        menu.Items.Add(QuickChoice("맞춤 (영상 전체)", () =>
        {
            _session.SetFitMode("contain");
            RefreshShell();
        }, _session.FitMode == "contain"));
        menu.Items.Add(QuickChoice("채우기 (화면 가득)", () =>
        {
            _session.SetFitMode("cover");
            RefreshShell();
        }, _session.FitMode == "cover"));
    }

    private void AddQuickHdrChoices(ContextMenu menu)
    {
        menu.Items.Add(QuickChoice("HDR 자동", () =>
        {
            _session.SetHdrMode(HdrMode.Auto);
            RefreshShell();
        }, _session.HdrMode == HdrMode.Auto));
        menu.Items.Add(QuickChoice("HDR 끄기", () =>
        {
            _session.SetHdrMode(HdrMode.Off);
            RefreshShell();
        }, _session.HdrMode == HdrMode.Off));
    }

    private void ShowQuickAdjustmentMenu()
    {
        if (_session.Current is null || !_engine.IsOpen) return;
        var menu = CreateQuickActionMenu();
        AddQuickFitChoices(menu);
        menu.Items.Add(QuickChoice("전체화면", ToggleFullscreen, _fullscreen));
        menu.Items.Add(new Separator());
        AddQuickHdrChoices(menu);
        menu.IsOpen = true;
    }

    private void ShowQuickSettingsMenu()
    {
        var menu = CreateQuickActionMenu();
        var autoNext = QuickChoice("다음 화 자동 재생", () => _session.AutoNext = !_session.AutoNext, _session.AutoNext);
        autoNext.IsEnabled = !_session.IsUrlSource || _session.IsYouTube;
        menu.Items.Add(autoNext);
        menu.Items.Add(QuickChoice("건너뛰기 자동", () => _session.SkipAutoEnabled = !_session.SkipAutoEnabled, _session.SkipAutoEnabled));
        var jump = QuickChoice($"이동 간격 ({_session.JumpSeconds}초)", () => { });
        foreach (var seconds in new[] { 5, 10, 15, 30, 60 })
        {
            jump.Items.Add(QuickChoice($"{seconds}초", () =>
            {
                _session.SetJumpSeconds(seconds);
                RefreshShell();
            }, _session.JumpSeconds == seconds));
        }
        menu.Items.Add(jump);
        menu.Items.Add(new Separator());
        AddQuickFitChoices(menu);
        menu.Items.Add(new Separator());
        AddQuickHdrChoices(menu);
        menu.IsOpen = true;
    }

    private void ShowQuickCaptureWindow()
    {
        if (!_session.CanCapture) return;
        OpenCaptureSheet();
        if (!_session.Shell.Capture.Open || CaptureSheet.Parent is not Panel parent) return;
        _quickCaptureParent = parent;
        _quickCaptureIndex = parent.Children.IndexOf(CaptureSheet);
        _quickCaptureMargin = CaptureSheet.Margin;
        parent.Children.Remove(CaptureSheet);
        CaptureSheet.Margin = new Thickness(12);
        var window = new Window
        {
            Title = "화면캡처",
            Owner = this,
            WindowStyle = WindowStyle.ToolWindow,
            ResizeMode = ResizeMode.NoResize,
            ShowInTaskbar = false,
            SizeToContent = SizeToContent.WidthAndHeight,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = new SolidColorBrush(Color.FromRgb(0x1C, 0x1C, 0x1E)),
            Content = CaptureSheet
        };
        _quickCaptureWindow = window;
        window.PreviewKeyDown += (_, e) =>
        {
            if (e.Key != Key.Escape) return;
            window.Close();
            e.Handled = true;
        };
        window.Closed += (_, _) =>
        {
            window.Content = null;
            CaptureSheet.Margin = _quickCaptureMargin;
            _quickCaptureParent?.Children.Insert(Math.Min(_quickCaptureIndex, _quickCaptureParent.Children.Count), CaptureSheet);
            _quickCaptureParent = null;
            _quickCaptureWindow = null;
            _session.CloseCaptureSheet();
            CaptureSheet.Visibility = Visibility.Collapsed;
        };
        window.Show();
    }
}
