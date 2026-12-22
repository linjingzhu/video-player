using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using VideoPlayer.Core.Playback;
using VideoPlayer.Core.Shell;
using VideoPlayer.Core.Subtitles;
using ContextMenu = System.Windows.Controls.ContextMenu;
using Separator = System.Windows.Controls.Separator;

namespace VideoPlayer.App;

public partial class MainWindow
{
    private ContextMenu? _quickActionMenu;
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
        FocusStage();
    }

    private void RefreshQuickMenuState()
    {
        if (!QuickMenuPopup.IsOpen) return;

        var hasMedia = _session.Current is not null && _engine.IsOpen;
        // Centred under the top edge, below the header while it is on screen.
        QuickMenuPanelControl.Width = Math.Min(708, Math.Max(280, (PlayerRoot.ActualWidth - 16) / Ui));
        var rendered = QuickMenuPanelControl.Width * Ui;
        QuickMenuPopup.HorizontalOffset = Math.Max(0, (PlayerRoot.ActualWidth - rendered) / 2);
        var header = CaptionBar.Visibility == Visibility.Visible ? CaptionHeight * Ui : 0;
        QuickMenuPopup.VerticalOffset = header + 8;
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
                ShowQuickCaptureSheet();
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
            LayoutTransform = UiScaleTransform,
            PlacementTarget = QuickMenuButton,
            Placement = PlacementMode.Bottom,
            Background = Tokens.Brush("SkinASurfaceBrush"),
            Foreground = Tokens.Brush("SkinATextBrush"),
            MinWidth = 220,
            MaxHeight = Math.Max(160, SystemParameters.WorkArea.Height - 80)
        };
        _quickActionMenu = menu;
        return menu;
    }

    private static MenuItem QuickChoice(string label, Action action, bool? selected = null, string? gesture = null)
    {
        var item = new MenuItem
        {
            Header = label,
            Background = Tokens.Brush("SkinASurfaceBrush"),
            Foreground = Tokens.Brush("SkinATextBrush"),
            IsCheckable = selected.HasValue,
            IsChecked = selected ?? false,
            InputGestureText = gesture ?? string.Empty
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
                if (_session.IsCapturing) return;
                if (_engine.SetVideoAspect(ratio)) _quickAspectRatio = ratio;
                else ReportFailure("화면 비율을 변경할 수 없습니다.");
            }, _quickAspectRatio == ratio));
        }
        menu.IsOpen = true;
    }

    private void AddQuickFitChoices(ContextMenu menu)
    {
        menu.Items.Add(QuickChoice("전체 보이게 (영상 전체)", () =>
        {
            _session.SetFitMode("contain");
            RefreshShell();
        }, _session.FitMode == "contain"));
        menu.Items.Add(QuickChoice("짧은 면 맞춤 (비율 유지)", () =>
        {
            _session.SetFitMode("crop");
            RefreshShell();
        }, _session.FitMode == "crop"));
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
        menu.Items.Add(QuickChoice("전체화면", ToggleFullscreen, _fullscreen, "Enter / F11"));
        menu.Items.Add(QuickChoice(UiCopy.AlwaysOnTopMenu, ToggleAlwaysOnTop, _session.AlwaysOnTop, "T"));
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
        menu.IsOpen = true;
    }

    private void ShowQuickCaptureSheet()
    {
        // Same dark top-right sheet as View > Capture. It used to be re-hosted in a
        // separate light window to dodge the video panel; the sheets are popups now.
        if (!_session.CanCapture) return;
        OpenCaptureSheet();
    }
}
