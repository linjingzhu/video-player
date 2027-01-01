using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using VideoPlayer.Core.Clip;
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
    private Point _quickActionAt;
    private DateTimeOffset _quickMenuDismissedByButton = DateTimeOffset.MinValue;

    private bool QuickMenuIsUp => QuickMenuPopup.IsOpen || _quickActionMenu is { IsOpen: true };

    // A press outside closes the panel by itself. When that press is on the quick-menu button, the click that follows must not open it again.
    private void QuickMenuPopup_Closed(object? sender, EventArgs e)
    {
        if (QuickMenuButton.IsMouseOver && Mouse.LeftButton == MouseButtonState.Pressed)
        {
            _quickMenuDismissedByButton = DateTimeOffset.UtcNow;
        }
    }

    private void ToggleQuickMenu()
    {
        if (QuickMenuPopup.IsOpen)
        {
            CloseQuickMenu();
            return;
        }

        var dismissed = DateTimeOffset.UtcNow - _quickMenuDismissedByButton < TimeSpan.FromSeconds(0.6);
        _quickMenuDismissedByButton = DateTimeOffset.MinValue;
        if (dismissed)
        {
            return;
        }

        CloseQuickMenu();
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
        ScaleForPopup(QuickMenuPanelControl);
        var rendered = QuickMenuPanelControl.Width * Ui;
        QuickMenuPopup.HorizontalOffset = Math.Max(0, (PlayerRoot.ActualWidth - rendered) / 2);
        var header = CaptionBar.Visibility == Visibility.Visible ? CaptionHeight * Ui : 0;
        QuickMenuPopup.VerticalOffset = header + 8;
        QuickMenuPanelControl.SetMediaState(hasMedia, _session.CanCapture, EditableQuickSubtitlePath() is not null, _session.IsYouTube);
    }

    private void QuickMenuPanel_CloseRequested(object? sender, EventArgs e)
    {
        CloseQuickMenu();
        QuickMenuButton.Focus();
    }

    private void QuickMenuPanel_ActionRequested(object? sender, QuickMenuActionEventArgs e)
    {
        // The follow-up menu opens where the panel was, under the tile that was pressed. The title bar's button is no anchor: that bar is a
        // popup which hides while a video plays, and a menu tied to a hidden element has no place of its own.
        _quickActionAt = new Point(QuickMenuPopup.HorizontalOffset + (e.Left * Ui), QuickMenuPopup.VerticalOffset);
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
            PlacementTarget = PlayerRoot,
            Placement = PlacementMode.Relative,
            HorizontalOffset = _quickActionAt.X,
            VerticalOffset = _quickActionAt.Y,
            Background = Tokens.Brush("SkinASurfaceBrush"),
            Foreground = Tokens.Brush("SkinATextBrush"),
            MinWidth = 220,
            MaxHeight = Math.Max(160, SystemParameters.WorkArea.Height - 80)
        };
        _quickActionMenu = menu;
        menu.Closed += (_, _) =>
        {
            if (ReferenceEquals(_quickActionMenu, menu)) _quickActionMenu = null;
            ApplyChromeVisibility();
            Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input, new Action(FocusStage));
        };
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
        _session.RefreshSubtitleFiles();
        var menu = CreateQuickActionMenu();
        AddQuickSubtitleGroup(menu, _session.Shell.Subtitles.PrimaryHeading,
            _session.Shell.Subtitles.PrimaryRows, secondary: false);
        AddQuickSubtitleGroup(menu, _session.Shell.Subtitles.SecondaryHeading,
            _session.Shell.Subtitles.SecondaryRows, secondary: true);
        menu.Items.Add(new Separator());
        if (WhyNoSubtitles() is { } nothing)
        {
            menu.Items.Add(new MenuItem { Header = nothing, IsEnabled = false });
        }
        menu.Items.Add(QuickChoice(UiCopy.OpenSubtitleFile, () => OpenSubtitleFile_Click(this, new RoutedEventArgs())));
        menu.IsOpen = true;
    }

    private string? WhyNoSubtitles()
        => _session.Shell.Subtitles.AvailablePaths.Count + _session.EmbeddedSubtitleTracks.Count > 0 ? null
            : _session.IsUrlSource ? UiCopy.NoSubtitles : UiCopy.NoSubtitleFiles;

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
            var choice = QuickChoice(row.Label,
                () => SelectQuickSubtitleFile(row.Path, secondary), selected);
            if (row.Path is not null) ShellMenuHooks.ListName(choice, row.Label, row.Path);
            group.Items.Add(choice);
        }
        if (_session.EmbeddedSubtitleTracks.Count > 0)
        {
            group.Items.Add(new Separator());
            foreach (var track in _session.EmbeddedSubtitleTracks)
            {
                var description = string.Join(" · ", new[] { AudioTrackMenu.LanguageName(track.Language), track.Title }
                    .Where(value => !string.IsNullOrWhiteSpace(value)));
                if (description.Length == 0) description = "언어 정보 없음";
                var label = $"내장 {track.Id}: {description}";
                var choice = QuickChoice(label,
                    () => SelectQuickEmbeddedSubtitle(track.Id, secondary), selectedId == track.Id);
                ShellMenuHooks.ListName(choice, label);
                group.Items.Add(choice);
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

    private void SelectQuickSubtitleFile(string? path, bool secondary, string? notice = null)
    {
        if (path is not null && !File.Exists(path))
        {
            ReportFailure(UiCopy.SubtitleFileMissing);
            return;
        }
        if (path is not null && string.Equals(path, QuickSubtitlePath(!secondary), StringComparison.OrdinalIgnoreCase))
        {
            SaySubtitleIsShown(secondary);
            return;
        }
        var previousPath = QuickSubtitlePath(secondary);
        SetQuickSessionSubtitle(path, secondary);
        if (!_engine.SelectSubtitleFile(path, secondary))
        {
            SetQuickSessionSubtitle(previousPath, secondary);
            if (path is not null) _session.ForgetSubtitleFile(path);
            ReportFailure(path is null ? "자막을 변경할 수 없습니다." : UiCopy.SubtitleUnreadable);
            return;
        }
        if (path is not null) ShowCaptionsForChoice(secondary);
        if (notice is not null) _session.Shell.ClipBanner.Show(ClipBannerKind.Info, notice);
        RefreshShell();
    }

    // mpv shows a track in one place only and passes over the second wish without a word.
    private void SaySubtitleIsShown(bool secondary)
    {
        _session.Shell.ClipBanner.Show(ClipBannerKind.Info, secondary ? UiCopy.SubtitleIsPrimary : UiCopy.SubtitleIsSecondary);
        RefreshShell();
    }

    private void SelectQuickEmbeddedSubtitle(int id, bool secondary)
    {
        if (_engine.SelectedSubtitleTrack(!secondary) == id)
        {
            SaySubtitleIsShown(secondary);
            return;
        }
        var previousPath = QuickSubtitlePath(secondary);
        SetQuickSessionSubtitle(null, secondary);
        if (!_engine.SelectSubtitleTrack(id, secondary))
        {
            SetQuickSessionSubtitle(previousPath, secondary);
            ReportFailure("내장 자막을 변경할 수 없습니다.");
            return;
        }
        ShowCaptionsForChoice(secondary);
        RefreshShell();
    }

    // Picking a subtitle while 자막 표시 is off would change nothing on the picture, so the choice turns it on.
    private void ShowCaptionsForChoice(bool secondary)
    {
        if (!secondary && !_session.Shell.Transport.CaptionsOn) TogglePrimaryCaptions();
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
                ReportFailure("편집할 자막 파일을 찾을 수 없습니다. 자막을 다시 선택해 주세요.");
                return;
            }
            _editedSubtitle = (path, File.GetLastWriteTimeUtc(path));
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
        ShowMainPage();
        var menu = CreateQuickActionMenu();
        // 채우기 stretches the picture to the window and mpv then passes over the ratio: none is ticked, and choosing one ends 채우기.
        foreach (var (label, ratio) in new[] { ("원본 비율", "-1"), ("16:9", "16:9"), ("4:3", "4:3") })
        {
            menu.Items.Add(QuickChoice(label, () =>
            {
                if (_session.IsCapturing) return;
                if (!_engine.SetVideoAspect(ratio))
                {
                    ReportFailure("화면 비율을 변경할 수 없습니다.");
                    return;
                }

                _quickAspectRatio = ratio;
                if (_session.FitMode == FitModes.Cover)
                {
                    _session.SetFitMode(FitModes.Contain);
                    RefreshShell();
                }
            }, _session.FitMode != FitModes.Cover && _quickAspectRatio == ratio));
        }
        menu.IsOpen = true;
    }

    private void AddQuickFitChoices(ContextMenu menu)
    {
        menu.Items.Add(QuickChoice(FitModes.ContainChoice, () =>
        {
            _session.SetFitMode("contain");
            RefreshShell();
        }, _session.FitMode == "contain"));
        menu.Items.Add(QuickChoice(FitModes.CropChoice, () =>
        {
            _session.SetFitMode("crop");
            RefreshShell();
        }, _session.FitMode == "crop"));
        menu.Items.Add(QuickChoice(FitModes.CoverChoice, () =>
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
        ShowMainPage();
        var menu = CreateQuickActionMenu();
        AddQuickFitChoices(menu);
        menu.Items.Add(new Separator());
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
        if (!autoNext.IsEnabled) autoNext.InputGestureText = DisabledReason("autoNext");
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
