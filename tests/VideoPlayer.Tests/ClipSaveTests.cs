using VideoPlayer.Core.Clip;
using VideoPlayer.Core.Library;
using VideoPlayer.Core.Playback;
using VideoPlayer.Core.Shell;
using VideoPlayer.Core.Summary;

namespace VideoPlayer.Tests;

public class ClipSaveTests
{
    [Fact]
    public void Sheet_v4_lock_copy_tokens_and_formats()
    {
        var sheet = PlayerShell.Boot().Clip;
        Assert.False(sheet.Open);
        Assert.Equal(ClipFormat.StreamCopy, sheet.Format);
        Assert.Equal(
            new[] { ClipFormat.StreamCopy, ClipFormat.Exact, ClipFormat.Webp, ClipFormat.Gif },
            sheet.Formats);
        Assert.Equal("구간 저장", sheet.Title);
        Assert.Equal("시작", sheet.StartLabel);
        Assert.Equal("끝", sheet.EndLabel);
        Assert.Equal("현재 위치로", sheet.SetFromNowLabel);
        Assert.True(sheet.HasSheetCurrentMarks);
        Assert.True(sheet.HasKeyboardIoMarks);
        Assert.False(sheet.HasVideoDragSelect);
        Assert.False(ClipSave.HasVideoDragSelect);
        Assert.True(ClipSave.HasSheetCurrentMarks);
        Assert.True(ClipSave.HasKeyboardIoMarks);
        Assert.True(sheet.HasSheetRangeHandles);
        Assert.True(ClipSave.HasSheetRangeHandles);
        Assert.False(sheet.HasEmptySeekRangeDrag);
        Assert.False(ClipSave.HasEmptySeekRangeDrag);
        Assert.Equal(8, sheet.HandleSizePx);
        Assert.Equal(ClipSave.HandleSizePx, sheet.HandleSizePx);
        Assert.False(sheet.ShowStartHandle);
        Assert.False(sheet.ShowEndHandle);
        Assert.Equal("", sheet.StartHandleLetter);
        Assert.Equal("", sheet.EndHandleLetter);
        Assert.Equal("길이", sheet.DurationLabel);
        Assert.Equal("형식", sheet.FormatLabel);
        Assert.Equal("원본 복사", ClipFormats.Label(ClipFormat.StreamCopy));
        Assert.Equal("webp", ClipFormats.Label(ClipFormat.Webp));
        Assert.Equal("gif", ClipFormats.Label(ClipFormat.Gif));
        Assert.Equal("fps", sheet.FpsLabel);
        Assert.Equal("원본", sheet.FpsText);
        Assert.Equal("왕복", sheet.PingPongLabel);
        Assert.Equal("팔레트", sheet.PaletteLabel);
        Assert.Equal("256색", sheet.PaletteValue);
        Assert.Equal("fps와 왕복은 webp·gif에서만 씁니다.", sheet.EncodingLockHint);
        Assert.Equal("키프레임 단위로 저장되어 고른 구간보다 길어질 수 있습니다.\n길이를 맞추려면 '정확히'를 고르세요.", sheet.KeyframeNotice);
        Assert.Equal("폴더", sheet.FolderFieldLabel);
        Assert.Equal("파일", sheet.FileFieldLabel);
        Assert.Equal("변경", sheet.ChangeFolderLabel);
        Assert.Equal("저장", sheet.SaveLabel);
        Assert.Equal("취소", sheet.CancelLabel);
        Assert.Equal(@"동영상\구간", sheet.FolderLabel);
        Assert.Equal(@"동영상\구간", ClipSave.DefaultFolderLabel);
        Assert.Equal("#1C1C1E", sheet.PanelColor);
        Assert.Equal("#D1D1D6", sheet.SaveColor);
        Assert.Equal(SkinA.Panel, sheet.PanelColor);
        Assert.Equal(SkinA.Accent, sheet.SaveColor);
        Assert.Equal("#D1D1D6", sheet.TickColor);
        Assert.Equal(SeriesOn.Accent, sheet.TickColor);
        Assert.Equal(ClipTickKind.Square, sheet.TickKind);
        Assert.Equal(2, sheet.TickSizePx);
        Assert.Equal(SkinA.IoTickSizePx, sheet.TickSizePx);
        Assert.False(sheet.RenderIoLetters);
        Assert.Equal("", sheet.InLetter);
        Assert.Equal("", sheet.OutLetter);
        Assert.False(sheet.HasPaletteControl);
        Assert.False(sheet.HasRecordButton);
        Assert.False(sheet.PingPong);
        Assert.False(ClipSave.DefaultPingPong);
        Assert.Null(sheet.Fps);
        Assert.Equal("원본", sheet.FpsText);
        Assert.True(SkinA.NoMockCaptionSentences);
        Assert.DoesNotContain("duration", sheet.DurationLabel, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("clip save", sheet.Title, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("captureFolder", AppSettings.ClipFolderKey, StringComparison.Ordinal);
        Assert.Equal("clipFolder", AppSettings.ClipFolderKey);
    }

    [Fact]
    public void Transport_has_no_record_button()
    {
        var shell = PlayerShell.Boot();
        Assert.False(shell.Transport.HasRecordButton);
        Assert.False(shell.Clip.HasRecordButton);
        Assert.False(ClipSave.HasRecordButton);
        Assert.Equal(8, shell.Transport.Order.Count);
        Assert.DoesNotContain("Record", Enum.GetNames<TransportControl>());
        Assert.DoesNotContain("Capture", Enum.GetNames<TransportControl>());
        Assert.DoesNotContain("Camera", Enum.GetNames<TransportControl>());
        Assert.DoesNotContain("MarkIn", Enum.GetNames<TransportControl>());
        Assert.DoesNotContain("MarkOut", Enum.GetNames<TransportControl>());
        Assert.True(shell.Clip.HasSheetCurrentMarks);
        Assert.False(shell.Clip.HasVideoDragSelect);
    }

    [Fact]
    public void Setting_a_mark_says_so_and_a_range_can_be_cleared()
    {
        using var workspace = new TempWorkspace();
        var video = workspace.File("show.mkv", [1]);
        var engine = new FakeMediaEngine { Duration = 80 };
        var session = new PlaybackSession(engine, workspace.Data);
        session.Open(video);

        Assert.False(session.HasRange);
        session.ClearRange();
        Assert.False(session.Shell.ClipBanner.Visible);

        session.SeekAbsolute(12);
        session.SetInMark();
        Assert.Equal("구간 시작을 00:00:12에 표시했습니다." + UiCopy.RangeClearHint, session.Shell.ClipBanner.Text);
        session.SeekAbsolute(28);
        session.SetOutMark();
        Assert.Equal("구간 끝을 00:00:28에 표시했습니다." + UiCopy.RangeClearHint, session.Shell.ClipBanner.Text);
        Assert.True(session.HasRange);

        session.ToggleLoopRange();
        Assert.True(session.LoopEnabled);
        session.ClearRange();
        Assert.False(session.HasRange);
        Assert.Null(session.Shell.Clip.InMark);
        Assert.Null(session.Shell.Clip.OutMark);
        Assert.False(session.LoopEnabled);
        Assert.Equal(UiCopy.RangeCleared, session.Shell.ClipBanner.Text);
    }

    [Fact]
    public void Clearing_the_range_leaves_a_whole_file_repeat_on()
    {
        using var workspace = new TempWorkspace();
        var video = workspace.File("show.mkv", [1]);
        var session = new PlaybackSession(new FakeMediaEngine { Duration = 80 }, workspace.Data);
        session.Open(video);
        session.TogglePlaybackLoop();
        Assert.True(session.FileLoopEnabled);
        session.SetInMark();
        session.ClearRange();
        Assert.True(session.FileLoopEnabled);
    }

    [Fact]
    public void Sheet_current_actions_set_in_and_out_to_playback_time()
    {
        using var workspace = new TempWorkspace();
        var video = workspace.File("show.mkv", [1]);
        var engine = new FakeMediaEngine { Duration = 80 };
        var session = new PlaybackSession(engine, workspace.Data);
        session.Open(video);
        session.OpenClipSheet();
        Assert.True(session.Shell.Clip.Open);
        Assert.True(session.Shell.Clip.CanMarkCurrent);
        Assert.True(session.Shell.Clip.HasSheetCurrentMarks);
        Assert.Equal(0, session.Shell.Clip.InMark);
        Assert.Equal(80, session.Shell.Clip.OutMark);
        Assert.True(session.Shell.Clip.ShowStartHandle);
        Assert.True(session.Shell.Clip.ShowEndHandle);

        session.SeekAbsolute(12);
        session.SetInMark();
        Assert.Equal(12, session.Shell.Clip.InMark);
        Assert.Equal(12, session.Shell.Clip.StartSeconds);
        Assert.True(session.Shell.Clip.ShowInTick);

        session.SeekAbsolute(28);
        session.SetOutMark();
        Assert.Equal(28, session.Shell.Clip.OutMark);
        Assert.Equal(28, session.Shell.Clip.EndSeconds);
        Assert.True(session.Shell.Clip.ShowOutTick);
        Assert.Equal("00:00:16", session.Shell.Clip.DurationText);
        Assert.True(session.Shell.Clip.CanSave);
        Assert.Equal(ClipTickKind.Square, session.Shell.Clip.TickKind);
        Assert.False(session.Shell.Clip.HasVideoDragSelect);
    }

    [Fact]
    public void Looking_at_the_sheet_leaves_the_whole_file_repeat_on()
    {
        using var workspace = new TempWorkspace();
        var video = workspace.File("show.mkv", [1]);
        var engine = new FakeMediaEngine { Duration = 80 };
        var session = new PlaybackSession(engine, workspace.Data);
        session.Open(video);
        session.TogglePlaybackLoop();
        session.OpenClipSheet();
        session.EnforceLoopRange();
        session.CloseClipSheet();
        session.EnforceLoopRange();

        Assert.True(session.FileLoopEnabled);
        Assert.False(session.LoopEnabled);
    }

    [Fact]
    public void Closing_the_sheet_while_a_save_runs_keeps_the_marks_that_are_being_saved()
    {
        using var workspace = new TempWorkspace();
        var video = workspace.File("show.mkv", [1]);
        var engine = new FakeMediaEngine { Duration = 100 };
        var session = new PlaybackSession(engine, workspace.Data);
        session.Open(video);
        session.SetClipFolder(Path.Combine(workspace.Root, "clips"));
        session.OpenClipSheet();
        var job = session.PrepareClipSave(out _)!;

        session.CloseClipSheet();
        session.FinishClipSave(job, ClipSave.Run(job, new FakeClipProcessRunner()));

        Assert.Equal(0, session.Shell.Clip.InMark);
        Assert.Equal(100, session.Shell.Clip.OutMark);
    }

    [Fact]
    public void Sheet_open_defaults_playhead_to_media_end()
    {
        using var workspace = new TempWorkspace();
        var video = workspace.File("show.mkv", [1]);
        var engine = new FakeMediaEngine { Duration = 100 };
        var session = new PlaybackSession(engine, workspace.Data);
        session.Open(video);
        session.SeekAbsolute(15);
        Assert.False(session.Shell.Clip.ShowStartHandle);
        session.OpenClipSheet();

        var clip = session.Shell.Clip;
        Assert.Equal(15, clip.InMark);
        Assert.Equal(100, clip.OutMark);
        Assert.Equal(15, clip.StartSeconds);
        Assert.Equal(100, clip.EndSeconds);
        Assert.Equal(85, clip.ClipDurationSeconds);
        Assert.True(clip.ShowStartHandle);
        Assert.True(clip.ShowEndHandle);
        Assert.True(clip.ShowInTick);
        Assert.True(clip.ShowOutTick);
        Assert.Equal(ClipTickKind.Square, clip.TickKind);
        Assert.Equal(8, clip.HandleSizePx);
        Assert.Equal("", clip.StartHandleLetter);
        Assert.False(clip.HasEmptySeekRangeDrag);
        Assert.True(clip.CanSave);
        Assert.Equal("show_000015-000140.mkv", clip.PreviewFileName);

        // Nobody chose these two: they go with the sheet, or 구간 반복 (L) would repeat them.
        session.CloseClipSheet();
        Assert.False(session.Shell.Clip.ShowStartHandle);
        Assert.False(session.Shell.Clip.ShowInTick);
        Assert.False(session.HasRange);
        Assert.False(session.LoopMenuEnabled);
    }

    [Fact]
    public void Closing_the_sheet_keeps_the_marks_the_viewer_set_and_drops_the_ones_it_filled_in()
    {
        using var workspace = new TempWorkspace();
        var engine = new FakeMediaEngine { Duration = 100 };
        var session = new PlaybackSession(engine, workspace.Data);
        session.Open(workspace.File("show.mkv", [1]));

        // Set before the sheet: the start stays, the end was filled in.
        session.SeekAbsolute(15);
        session.SetInMark();
        session.OpenClipSheet();
        Assert.Equal(100, session.Shell.Clip.OutMark);
        session.CloseClipSheet();
        Assert.Equal(15, session.Shell.Clip.InMark);
        Assert.Null(session.Shell.Clip.OutMark);

        // Moved in the sheet: it is the viewer's now.
        session.OpenClipSheet();
        session.MoveClipHandle(ClipHandle.End, 40);
        session.CloseClipSheet();
        Assert.Equal(15, session.Shell.Clip.InMark);
        Assert.Equal(40, session.Shell.Clip.OutMark);

        // 지금 in the sheet sets a mark just as the key does.
        session.ClearRange();
        session.OpenClipSheet();
        session.SeekAbsolute(60);
        session.SetInMark();
        session.CloseClipSheet();
        Assert.Equal(60, session.Shell.Clip.InMark);
        Assert.Null(session.Shell.Clip.OutMark);
    }

    [Fact]
    public void A_saved_part_stays_marked_for_the_next_format()
    {
        using var workspace = new TempWorkspace();
        var session = new PlaybackSession(new FakeMediaEngine { Duration = 100 }, workspace.Data);
        session.Open(workspace.File("show.mkv", [1]));
        session.SeekAbsolute(15);
        session.OpenClipSheet();
        var job = session.PrepareClipSave(out _);
        session.FinishClipSave(job!, new ClipRunResult(true, workspace.File("out.mkv", [1]), ClipBannerKind.None, "", false, []));

        session.CloseClipSheet();
        Assert.Equal(15, session.Shell.Clip.InMark);
        Assert.Equal(100, session.Shell.Clip.OutMark);
    }

    [Fact]
    public void Sheet_open_fills_missing_end_and_keeps_existing_in()
    {
        using var workspace = new TempWorkspace();
        var video = workspace.File("show.mkv", [1]);
        var engine = new FakeMediaEngine { Duration = 60 };
        var session = new PlaybackSession(engine, workspace.Data);
        session.Open(video);
        session.SeekAbsolute(10);
        session.SetInMark();
        session.SeekAbsolute(25);
        session.OpenClipSheet();
        Assert.Equal(10, session.Shell.Clip.InMark);
        Assert.Equal(60, session.Shell.Clip.OutMark);
    }

    [Fact]
    public void Handles_and_sheet_actions_move_the_same_two_points()
    {
        using var workspace = new TempWorkspace();
        var video = workspace.File("show.mkv", [1]);
        var engine = new FakeMediaEngine { Duration = 80 };
        var session = new PlaybackSession(engine, workspace.Data);
        session.Open(video);
        session.SeekAbsolute(12);
        session.OpenClipSheet();
        Assert.Equal(12, session.Shell.Clip.StartSeconds);
        Assert.Equal(80, session.Shell.Clip.EndSeconds);

        session.MoveClipHandle(ClipHandle.Start, 20);
        session.MoveClipHandle(ClipHandle.End, 44);
        Assert.Equal(20, session.Shell.Clip.InMark);
        Assert.Equal(44, session.Shell.Clip.OutMark);
        Assert.Equal(20, session.Shell.Clip.StartSeconds);
        Assert.Equal(44, session.Shell.Clip.EndSeconds);

        session.SeekAbsolute(18);
        session.SetInMark();
        Assert.Equal(18, session.Shell.Clip.InMark);
        Assert.Equal(44, session.Shell.Clip.OutMark);

        session.SeekAbsolute(50);
        session.SetOutMark();
        Assert.Equal(18, session.Shell.Clip.StartSeconds);
        Assert.Equal(50, session.Shell.Clip.EndSeconds);

        session.CloseClipSheet();
        session.MoveClipHandle(ClipHandle.End, 70);
        Assert.Equal(50, session.Shell.Clip.OutMark);
        Assert.False(session.Shell.Clip.ShowStartHandle);
    }

    [Fact]
    public void Empty_seek_does_not_create_a_range()
    {
        Assert.False(ClipSave.HasEmptySeekRangeDrag);
        Assert.False(PlayerShell.Boot().Clip.HasEmptySeekRangeDrag);
        Assert.Equal(
            (12d, 40d),
            ClipSave.SheetOpenRange(null, null, 12, 40));
        Assert.Equal(
            (5d, 40d),
            ClipSave.SheetOpenRange(5, null, 12, 40));
        Assert.Equal(
            (12d, 30d),
            ClipSave.SheetOpenRange(null, 30, 12, 40));
        Assert.Equal(
            (5d, 30d),
            ClipSave.SheetOpenRange(5, 30, 12, 40));
        Assert.Equal(0, ClipSave.TimeFromSeekX(7, 100, 8, 40));
        Assert.InRange(ClipSave.HandleLeft(0, 100, 8), 6.9, 7.1);
    }

    [Fact]
    public void Save_exports_the_open_sheet_range_only()
    {
        using var workspace = new TempWorkspace();
        var video = workspace.File("show.mkv", [1]);
        var dest = Path.Combine(workspace.Root, "구간");
        var engine = new FakeMediaEngine { Duration = 100 };
        var session = new PlaybackSession(engine, workspace.Data);
        session.Open(video);
        session.SeekAbsolute(15);
        session.SetClipFolder(dest);
        session.OpenClipSheet();
        var runner = new FakeClipProcessRunner();

        var result = session.RunClipSave(runner);

        Assert.True(result.Saved);
        Assert.Equal("show_000015-000140.mkv", Path.GetFileName(result.Path));
        Assert.Contains("-ss", runner.LastArguments);
        Assert.Equal("15", runner.LastArguments[runner.LastArguments.IndexOf("-ss") + 1]);
        Assert.Contains("-t", runner.LastArguments);
        Assert.Equal("85", runner.LastArguments[runner.LastArguments.IndexOf("-t") + 1]);
    }

    [Fact]
    public void A_stream_copy_longer_than_the_range_says_what_was_written()
    {
        using var workspace = new TempWorkspace();
        var video = workspace.File("show.mkv", [1]);
        var engine = new FakeMediaEngine { Duration = 100 };
        var session = new PlaybackSession(engine, workspace.Data);
        session.Open(video);
        session.SeekAbsolute(5);
        session.SetClipFolder(Path.Combine(workspace.Root, "clips"));
        session.OpenClipSheet();
        session.SeekAbsolute(15);
        session.SetOutMark();
        var runner = new FakeClipProcessRunner { Stderr = "  Duration: 00:00:15.00, start: 0.000000, bitrate: 7528 kb/s" };

        var result = session.RunClipSave(runner);

        Assert.True(result.Saved);
        Assert.Equal(15, result.ActualSeconds!.Value, 2);
        Assert.Contains("키프레임 단위라 00:00:15", session.Shell.ClipBanner.Text, StringComparison.Ordinal);
        Assert.Contains("선택한 구간 00:00:10", session.Shell.ClipBanner.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void The_banner_reports_the_job_that_ran_not_the_sheet_as_it_is_when_ffmpeg_ends()
    {
        using var workspace = new TempWorkspace();
        var video = workspace.File("show.mkv", [1]);
        var engine = new FakeMediaEngine { Duration = 100 };
        var session = new PlaybackSession(engine, workspace.Data);
        session.Open(video);
        session.SeekAbsolute(5);
        session.SetClipFolder(Path.Combine(workspace.Root, "clips"));
        session.OpenClipSheet();
        session.SeekAbsolute(15);
        session.SetOutMark();
        var job = session.PrepareClipSave(out _)!;
        var result = ClipSave.Run(job, new FakeClipProcessRunner { Stderr = "  Duration: 00:00:15.00, start: 0.000000, bitrate: 7528 kb/s" });

        // The sheet stays open while ffmpeg runs: the person switches it to 정확히 and moves the end mark.
        session.SetClipFormat(ClipFormat.Exact);
        session.SeekAbsolute(60);
        session.SetOutMark();
        session.FinishClipSave(job, result);

        Assert.Contains("키프레임 단위라 00:00:15", session.Shell.ClipBanner.Text, StringComparison.Ordinal);
        Assert.Contains("선택한 구간 00:00:10", session.Shell.ClipBanner.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void Esc_and_the_cancel_button_end_a_clip_save_only_where_it_is_the_thing_in_front()
    {
        var code = RepoSources.MainWindowCode();
        var clip = code.IndexOf("if (e.Key == Key.Escape && ClipSaveTakesEsc() && (ClipSheetOfRunningSave || !EscClosesSomething))", StringComparison.Ordinal);
        Assert.True(clip > 0);
        Assert.True(clip < code.IndexOf("if (e.Key == Key.Escape && (SummaryRunning || DownloadRunning) && !EscClosesSomething)", StringComparison.Ordinal));
        // The sheet of another video looks the same, but its 취소 is not about the save that still runs for the first one.
        Assert.Contains("=> _clipSaving && _session.Shell.Clip.Open && _session.Current?.Path == _clipSource;", code, StringComparison.Ordinal);
        var cancel = code[code.IndexOf("private void ClipCancel_Click(", StringComparison.Ordinal)..];
        Assert.Contains("if (ClipSheetOfRunningSave)", cancel[..cancel.IndexOf("CancelClipSave();", StringComparison.Ordinal)], StringComparison.Ordinal);
        Assert.Contains("_clipSource = job.SourcePath;", code, StringComparison.Ordinal);
        Assert.True(clip < code.IndexOf("e.Key == Key.Escape && FloatingChromeHasKeyboardFocus()", StringComparison.Ordinal));
        Assert.Contains("_clipRunner = new FfmpegClipRunner(_clipRunner.Executable);", code, StringComparison.Ordinal);
        Assert.Contains("취소는 Esc", UiCopy.ClipSaving, StringComparison.Ordinal);
    }

    [Fact]
    public void A_save_that_ends_after_another_file_was_opened_reports_itself_and_leaves_the_new_sheet_open()
    {
        using var workspace = new TempWorkspace();
        var video = workspace.File("show.mkv", [1]);
        var other = workspace.File("other.mkv", [2]);
        var engine = new FakeMediaEngine { Duration = 100 };
        var session = new PlaybackSession(engine, workspace.Data);
        session.Open(video);
        session.SetClipFolder(Path.Combine(workspace.Root, "clips"));
        session.OpenClipSheet();
        var job = session.PrepareClipSave(out _)!;
        var result = ClipSave.Run(job, new FakeClipProcessRunner());

        session.Open(other);
        session.OpenClipSheet();
        session.FinishClipSave(job, result);

        Assert.True(result.Saved);
        Assert.True(session.Shell.Clip.Open);
        Assert.Contains("저장됨", session.Shell.ClipBanner.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void The_duration_line_of_the_written_file_is_read_and_missing_text_gives_nothing()
    {
        Assert.Equal(10.04, ClipSave.ParseOutputSeconds("Input #0, mov\n  Duration: 00:00:10.04, start: 0.000000, bitrate: 1")!.Value, 2);
        Assert.Equal(3725.5, ClipSave.ParseOutputSeconds("  Duration: 01:02:05.50, start: 0")!.Value, 2);
        Assert.Null(ClipSave.ParseOutputSeconds("no statistics here"));
        Assert.Null(ClipSave.ParseOutputSeconds(null));
    }

    [Fact]
    public void Keyboard_io_marks_still_work_without_opening_the_sheet()
    {
        using var workspace = new TempWorkspace();
        var video = workspace.File("marks.mkv", [1]);
        var engine = new FakeMediaEngine { Duration = 50 };
        var session = new PlaybackSession(engine, workspace.Data);
        session.Open(video);
        Assert.False(session.Shell.Clip.Open);
        session.SeekAbsolute(8);
        session.SetInMark();
        session.SeekAbsolute(19);
        session.SetOutMark();
        Assert.Equal(8, session.Shell.Clip.InMark);
        Assert.Equal(19, session.Shell.Clip.OutMark);
        Assert.True(session.Shell.Clip.ShowInTick);
        Assert.True(session.Shell.Clip.ShowOutTick);
        Assert.True(session.Shell.Clip.HasKeyboardIoMarks);

        session.OpenClipSheet();
        Assert.Equal(8, session.Shell.Clip.InMark);
        Assert.Equal(19, session.Shell.Clip.OutMark);
        Assert.True(session.Shell.Clip.ShowStartHandle);
        Assert.True(session.Shell.Clip.ShowEndHandle);
        session.SeekAbsolute(22);
        session.SetInMark();
        Assert.Equal(22, session.Shell.Clip.InMark);
        Assert.Equal(19, session.Shell.Clip.OutMark);
        Assert.True(session.Shell.Clip.Open);
    }

    [Fact]
    public void Url_source_does_not_open_clip_save()
    {
        using var workspace = new TempWorkspace();
        var engine = new FakeMediaEngine { Duration = 40 };
        var session = new PlaybackSession(engine, workspace.Data);
        Assert.True(session.OpenUrl("https://example.com/video.mp4").Success);
        Assert.False(session.CanClipSave);
        session.OpenClipSheet();
        Assert.False(session.Shell.Clip.Open);
        Assert.False(session.Shell.Clip.ShowStartHandle);
        session.MoveClipHandle(ClipHandle.Start, 10);
        Assert.Null(session.Shell.Clip.InMark);
        Assert.False(session.Shell.FileOnly.ClipSave);
    }

    [Fact]
    public void Sheet_extra_controls_are_current_marks_not_video_drag()
    {
        var mainXaml = ReadRepoFile(Path.Combine("src", "VideoPlayer.App", "MainWindow.xaml"));
        var codeBehind = RepoSources.MainWindowCode();
        Assert.Contains("ToolTip=\"현재 위치를 구간 시작으로 (I)\" AutomationProperties.Name=\"현재 위치를 구간 시작으로\"", mainXaml, StringComparison.Ordinal);
        Assert.Contains("ToolTip=\"현재 위치를 구간 끝으로 (O)\" AutomationProperties.Name=\"현재 위치를 구간 끝으로\"", mainXaml, StringComparison.Ordinal);
        Assert.Contains("x:Name=\"ClipMarkStartButton\"", mainXaml, StringComparison.Ordinal);
        Assert.Contains("x:Name=\"ClipMarkEndButton\"", mainXaml, StringComparison.Ordinal);
        Assert.Contains("case Key.I:", codeBehind, StringComparison.Ordinal);
        Assert.Contains("case Key.O:", codeBehind, StringComparison.Ordinal);
        Assert.Contains("_session.SetInMark();", codeBehind, StringComparison.Ordinal);
        Assert.Contains("_session.SetOutMark();", codeBehind, StringComparison.Ordinal);
        Assert.Contains("x:Name=\"InTick\"", mainXaml, StringComparison.Ordinal);
        Assert.Contains("x:Name=\"OutTick\"", mainXaml, StringComparison.Ordinal);
        Assert.DoesNotContain("x:Name=\"StartHandle\"", mainXaml, StringComparison.Ordinal);
        Assert.DoesNotContain("x:Name=\"EndHandle\"", mainXaml, StringComparison.Ordinal);
        Assert.DoesNotContain("ClipHandle_DragDelta", codeBehind, StringComparison.Ordinal);
        Assert.DoesNotContain("I/O", mainXaml, StringComparison.Ordinal);
        Assert.DoesNotContain("EmptySeekRange", codeBehind, StringComparison.Ordinal);
        Assert.DoesNotContain("CreateRangeFromSeek", codeBehind, StringComparison.Ordinal);
        Assert.DoesNotContain("DragSelect", mainXaml, StringComparison.Ordinal);
        Assert.DoesNotContain("DragSelect", codeBehind, StringComparison.Ordinal);
        Assert.DoesNotContain("VideoDrag", codeBehind, StringComparison.Ordinal);
        Assert.Contains("MouseLeftButtonDown=\"Video_Click\"", mainXaml, StringComparison.Ordinal);
        var videoClick = SliceBetween(codeBehind, "private void Video_Click", "private void SeekSlider_Committed");
        Assert.Contains("_session.PlayPause();", videoClick, StringComparison.Ordinal);
        Assert.DoesNotContain("SetInMark", videoClick, StringComparison.Ordinal);
        Assert.DoesNotContain("SetOutMark", videoClick, StringComparison.Ordinal);
    }

    [Fact]
    public void Stream_copy_keeps_the_source_extension()
    {
        Assert.Equal("show_000010-000020.mp4",
            ClipSave.FileName("show", 10, 20, ClipFormat.StreamCopy, @"C:\Videos\show.mp4"));
        Assert.Equal("clip_000000-000002.mkv",
            ClipSave.FileName("clip", 0, 2, ClipFormat.StreamCopy, "clip.mkv"));
        Assert.Equal("clip_000000-000002.mov",
            ClipSave.FileName("clip", 0, 2, ClipFormat.StreamCopy, "clip.MOV"));
        Assert.Equal("clip_000000-000002.webp",
            ClipSave.FileName("clip", 0, 2, ClipFormat.Webp, "clip.mkv"));
        Assert.Equal("clip_000000-000002.gif",
            ClipSave.FileName("clip", 0, 2, ClipFormat.Gif, "clip.mp4"));
    }

    [Fact]
    public void Save_is_disabled_when_end_is_before_start_or_under_one_second()
    {
        Assert.False(ClipSave.IsValidRange(20, 10));
        Assert.False(ClipSave.CanSave(true, 20, 10));
        Assert.False(ClipSave.CanSave(true, 10, 10.5));
        Assert.True(ClipSave.CanSave(true, 10, 11));
        Assert.False(ClipSave.CanSave(false, 10, 20));

        using var workspace = new TempWorkspace();
        var video = workspace.File("range.mkv", [1]);
        var engine = new FakeMediaEngine { Duration = 40 };
        var session = new PlaybackSession(engine, workspace.Data);
        session.Open(video);
        session.SeekAbsolute(20);
        session.SetInMark();
        session.SeekAbsolute(10);
        session.SetOutMark();
        session.OpenClipSheet();
        Assert.False(session.Shell.Clip.CanSave);
        Assert.True(session.Shell.Clip.EndSeconds < session.Shell.Clip.StartSeconds);

        var result = session.RunClipSave(new FakeClipProcessRunner());
        Assert.False(result.Saved);
        Assert.Equal(UiCopy.ClipTooShort, result.Banner);
        Assert.True(session.Shell.Clip.Open);
    }

    [Fact]
    public void Stream_copy_locks_fps_pingpong_and_shows_keyframe_notice()
    {
        var sheet = PlayerShell.Boot().Clip;
        Assert.Equal(ClipFormat.StreamCopy, sheet.Format);
        Assert.False(sheet.FpsEnabled);
        Assert.False(sheet.PingPongEnabled);
        Assert.False(sheet.PaletteNoticeVisible);
        Assert.True(sheet.KeyframeNoticeVisible);
        Assert.True(sheet.EncodingLockHintVisible);
        Assert.False(ClipSave.EncodingEnabled(ClipFormat.StreamCopy));
        Assert.Null(ClipSave.EffectiveFps(ClipFormat.StreamCopy, 15));
        Assert.False(ClipSave.EffectivePingPong(ClipFormat.StreamCopy, true));
    }

    [Theory]
    [InlineData(ClipFormat.Webp)]
    [InlineData(ClipFormat.Gif)]
    public void Animated_formats_enable_fps_and_pingpong(ClipFormat format)
    {
        var sheet = PlayerShell.Boot().Clip;
        sheet.Format = format;
        Assert.True(sheet.FpsEnabled);
        Assert.True(sheet.PingPongEnabled);
        Assert.False(sheet.KeyframeNoticeVisible);
        Assert.False(sheet.EncodingLockHintVisible);
        Assert.Equal(format == ClipFormat.Gif, sheet.PaletteNoticeVisible);
        Assert.True(ClipSave.EncodingEnabled(format));
        Assert.Equal(15, ClipSave.EffectiveFps(format, 15));
        Assert.True(ClipSave.EffectivePingPong(format, true));
    }

    [Fact]
    public void Gif_palette_is_notice_only()
    {
        var sheet = PlayerShell.Boot().Clip;
        sheet.Format = ClipFormat.Gif;
        Assert.True(sheet.PaletteNoticeVisible);
        Assert.False(sheet.HasPaletteControl);
        Assert.Equal(256, ClipSave.GifPaletteColors);
        Assert.Equal("256색", UiCopy.ClipPaletteValue);
        Assert.Equal("팔레트", UiCopy.ClipPalette);
    }

    [Theory]
    [InlineData(null, 1, 15)]
    [InlineData(null, -1, null)]
    [InlineData(15, -1, 14)]
    [InlineData(1, -1, null)]
    [InlineData(60, 1, 60)]
    [InlineData(0, 0, 1)]
    public void Fps_is_source_or_one_through_sixty(int? current, int delta, int? expected)
    {
        if (delta == 0)
        {
            Assert.Equal(expected, ClipSave.ClampFps(current));
            return;
        }

        Assert.Equal(expected, ClipSave.NudgeFps(current, delta));
    }

    [Fact]
    public void Filename_is_stem_hhmmss_range_and_extension()
    {
        Assert.Equal(
            "드라마_001204-001420.gif",
            ClipSave.FileName("드라마", 12 * 60 + 4, 14 * 60 + 20, ClipFormat.Gif, "show.mkv"));
        Assert.Equal(
            "드라마_S02E03_001204-001420.mkv",
            ClipSave.FileName("드라마_S02E03", 12 * 60 + 4, 14 * 60 + 20, ClipFormat.StreamCopy, "드라마_S02E03.mkv"));
        Assert.Equal(
            "lighthouse_000000-000001.webp",
            ClipSave.FileName("lighthouse", 0, 1, ClipFormat.Webp, "lighthouse.mp4"));
        Assert.Equal("safe_name_000010-000020.mp4",
            ClipSave.FileName("safe/name", 10, 20, ClipFormat.StreamCopy, "movie.mp4"));
        Assert.Equal("gif", ClipFormats.Extension(ClipFormat.Gif, "a.mkv"));
        Assert.Equal("webp", ClipFormats.Extension(ClipFormat.Webp, "a.mkv"));
        Assert.Equal("mkv", ClipFormats.Extension(ClipFormat.StreamCopy, "a.mkv"));
    }

    [Theory]
    [InlineData(0.99, false)]
    [InlineData(1.0, true)]
    [InlineData(2.16, true)]
    public void Minimum_duration_is_one_second(double seconds, bool expected)
        => Assert.Equal(expected, ClipSave.IsLongEnough(seconds));

    [Theory]
    [InlineData(ClipFormat.Gif)]
    [InlineData(ClipFormat.Webp)]
    public void An_encoded_clip_limits_what_is_read_so_the_round_trip_is_whole(ClipFormat format)
    {
        var job = new ClipJob("show.mkv", "show", "/tmp/out", 10, 15, format, 15, true);
        var args = ClipSave.BuildArguments(job, "/tmp/out/show.bin").ToList();
        Assert.Equal(["-y", "-ss", "10", "-t", "5", "-i", "show.mkv"], args.Take(7));
        Assert.Equal(1, args.Count(arg => arg == "-t"));
    }

    [Fact]
    public void Exact_cut_re_encodes_to_mp4_with_h264_and_aac_and_names_the_range_in_the_file()
    {
        var job = new ClipJob("show.mkv", "show", "/tmp/out", 12.5, 20, ClipFormat.Exact, 15, true);
        var args = ClipSave.BuildArguments(job, "/tmp/out/show_000012-000020.mp4");
        Assert.Equal(["-y", "-ss", "12.5", "-i", "show.mkv", "-t", "7.5"], args.Take(7));
        Assert.Contains("libx264", args);
        Assert.Contains("aac", args);
        Assert.DoesNotContain("copy", args);
        Assert.DoesNotContain("-an", args);
        // yuv420p cannot hold an odd side (ffmpeg: "width not divisible by 2 (1919x1080)"), so the picture is rounded down to even before the encoder.
        var list = args.ToList();
        Assert.Equal(ClipSave.EvenSizeFilter, list[list.IndexOf("-vf") + 1]);
        Assert.True(list.IndexOf("-vf") < list.IndexOf("libx264"));
        Assert.Equal("/tmp/out/show_000012-000020.mp4", args[^1]);
        Assert.Equal("mp4", ClipFormats.Extension(ClipFormat.Exact, "show.mkv"));
        Assert.Equal("정확히", ClipFormats.Label(ClipFormat.Exact));
        Assert.Equal(ClipFormat.Exact, ClipFormats.Parse("exact"));
        Assert.False(ClipFormats.EncodingEnabled(ClipFormat.Exact));
        Assert.True(ClipFormats.ExactNoticeVisible(ClipFormat.Exact));
        Assert.False(ClipFormats.KeyframeNoticeVisible(ClipFormat.Exact));
        Assert.Equal(ClipFormat.StreamCopy, ClipSave.DefaultFormat);
    }

    [Fact]
    public void The_package_script_refuses_an_ffmpeg_without_libx264_or_aac()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        string? script = null;
        while (dir is not null && script is null)
        {
            var candidate = Path.Combine(dir.FullName, "scripts", "package-release.ps1");
            script = File.Exists(candidate) ? candidate : null;
            dir = dir.Parent;
        }

        Assert.NotNull(script);
        var text = File.ReadAllText(script!);
        Assert.Contains("libx264", text, StringComparison.Ordinal);
        Assert.Contains("does not list the aac encoder", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Stream_copy_args_ignore_fps_and_pingpong()
    {
        var job = new ClipJob("show.mkv", "show", "/tmp/out", 724, 860, ClipFormat.StreamCopy, 15, true);
        var args = ClipSave.BuildArguments(job, "/tmp/out/show_001204-001420.mkv");
        Assert.Contains("-c", args);
        Assert.Contains("copy", args);
        Assert.DoesNotContain("-vf", args);
        Assert.DoesNotContain(args, value => value.Contains("fps=", StringComparison.Ordinal));
        Assert.DoesNotContain(args, value => value.Contains("reverse", StringComparison.Ordinal));
        Assert.DoesNotContain(args, value => value.Contains("palette", StringComparison.Ordinal));
        Assert.Null(ClipSave.VideoFilter(job));
    }

    [Fact]
    public void Webp_reencodes_with_fps_and_pingpong()
    {
        var job = new ClipJob("show.mkv", "show", "/tmp/out", 10, 20, ClipFormat.Webp, 15, true);
        var args = ClipSave.BuildArguments(job, "/tmp/out/show_000010-000020.webp");
        Assert.Contains("-an", args);
        Assert.Contains("libwebp", args);
        Assert.Contains("-vf", args);
        var filter = args[args.ToList().IndexOf("-vf") + 1];
        Assert.Contains("fps=15", filter, StringComparison.Ordinal);
        Assert.Contains("reverse", filter, StringComparison.Ordinal);
        Assert.DoesNotContain("palettegen", filter, StringComparison.Ordinal);
        Assert.DoesNotContain("copy", args);
    }

    [Fact]
    public void Gif_reencodes_with_fps_and_pingpong_like_webp()
    {
        var job = new ClipJob("show.mkv", "show", "/tmp/out", 10, 20, ClipFormat.Gif, 15, true);
        var args = ClipSave.BuildArguments(job, "/tmp/out/show_000010-000020.gif");
        Assert.Contains("-an", args);
        Assert.Contains("-vf", args);
        Assert.DoesNotContain("copy", args);
        Assert.DoesNotContain("libwebp", args);
        var filter = args[args.ToList().IndexOf("-vf") + 1];
        Assert.Contains("fps=15", filter, StringComparison.Ordinal);
        Assert.Contains("reverse", filter, StringComparison.Ordinal);
        Assert.Contains("palettegen=max_colors=256", filter, StringComparison.Ordinal);
        Assert.True(ClipSave.EncodingEnabled(ClipFormat.Gif));
        Assert.True(ClipSave.EffectivePingPong(ClipFormat.Gif, true));
        Assert.Equal(15, ClipSave.EffectiveFps(ClipFormat.Gif, 15));
    }

    [Fact]
    public void Gif_uses_256_color_palette_without_a_control()
    {
        var job = new ClipJob("show.mkv", "show", "/tmp/out", 10, 20, ClipFormat.Gif, 15, false);
        var filter = ClipSave.VideoFilter(job);
        Assert.NotNull(filter);
        Assert.Contains("fps=15", filter, StringComparison.Ordinal);
        Assert.Contains("palettegen=max_colors=256", filter, StringComparison.Ordinal);
        Assert.DoesNotContain("reverse", filter, StringComparison.Ordinal);
        Assert.False(ClipSave.HasPaletteControl);
    }

    [Fact]
    public void Io_marks_and_tick_ratios_have_no_letters()
    {
        using var workspace = new TempWorkspace();
        var video = workspace.File("드라마.mkv", [1]);
        var engine = new FakeMediaEngine { Duration = 42 * 60 + 10 };
        var session = new PlaybackSession(engine, workspace.Data);
        session.Open(video);
        session.SeekAbsolute(12 * 60 + 4);
        session.SetInMark();
        session.SeekAbsolute(14 * 60 + 20);
        session.SetOutMark();
        session.OpenClipSheet();

        var clip = session.Shell.Clip;
        Assert.Equal(12 * 60 + 4, clip.InMark);
        Assert.Equal(14 * 60 + 20, clip.OutMark);
        Assert.Equal("00:12:04", clip.StartText);
        Assert.Equal("00:14:20", clip.EndText);
        Assert.Equal("00:02:16", clip.DurationText);
        Assert.True(clip.ShowInTick);
        Assert.True(clip.ShowOutTick);
        Assert.True(clip.ShowStartHandle);
        Assert.True(clip.ShowEndHandle);
        Assert.Equal("", clip.StartHandleLetter);
        Assert.Equal("", clip.EndHandleLetter);
        Assert.False(clip.HasEmptySeekRangeDrag);
        Assert.False(clip.RenderIoLetters);
        Assert.Equal("", clip.InLetter);
        Assert.Equal("", clip.OutLetter);
        Assert.Equal(ClipTickKind.Square, clip.TickKind);
        Assert.Equal(2, clip.TickSizePx);
        Assert.Equal(0, ClipSave.TickRatio(null, engine.Duration));
        Assert.InRange(ClipSave.TickRatio(clip.InMark, engine.Duration), 0.28, 0.30);
        Assert.True(clip.CanSave);
        Assert.Equal("드라마_001204-001420.mkv", clip.PreviewFileName);
    }

    [Fact]
    public void Folder_defaults_to_videos_clip_not_pictures_or_capture()
    {
        using var workspace = new TempWorkspace();
        var session = new PlaybackSession(new FakeMediaEngine(), workspace.Data);
        Assert.Equal(@"동영상\구간", session.Shell.Clip.FolderLabel);
        Assert.Equal(ClipSave.DefaultFolderPath(), session.Shell.Clip.FolderPath);
        Assert.DoesNotContain("Pictures", session.Shell.Clip.FolderLabel, StringComparison.Ordinal);
        Assert.DoesNotContain("captureFolder", session.Settings.ToJson(), StringComparison.Ordinal);

        var dest = Path.Combine(workspace.Root, "Exports");
        Directory.CreateDirectory(dest);
        Assert.True(session.SetClipFolder(dest));
        var json = File.ReadAllText(Path.Combine(workspace.Data, AppSettings.FileName));
        Assert.Contains("clipFolder", json, StringComparison.Ordinal);
        Assert.DoesNotContain("captureFolder", json, StringComparison.Ordinal);
        Assert.Equal("Exports", session.Shell.Clip.FolderLabel);

        var reopened = new PlaybackSession(new FakeMediaEngine(), workspace.Data);
        Assert.Equal(Path.GetFullPath(dest), Path.GetFullPath(reopened.Shell.Clip.FolderPath));
    }

    [Fact]
    public void Remote_clip_folder_is_rejected()
    {
        using var workspace = new TempWorkspace();
        var session = new PlaybackSession(new FakeMediaEngine(), workspace.Data);
        Assert.False(session.SetClipFolder("https://example.com/clips"));
        Assert.False(session.SetClipFolder(@"\\server\clips"));
        Assert.Equal(@"동영상\구간", session.Shell.Clip.FolderLabel);
    }

    [Fact]
    public void Save_writes_gif_preview_name_through_runner()
    {
        using var workspace = new TempWorkspace();
        var video = workspace.File("드라마.mkv", [1]);
        var dest = Path.Combine(workspace.Root, "구간");
        var engine = new FakeMediaEngine { Duration = 100 };
        var session = new PlaybackSession(engine, workspace.Data);
        session.Open(video);
        session.SeekAbsolute(12);
        session.SetInMark();
        session.SeekAbsolute(20);
        session.SetOutMark();
        session.SetClipFolder(dest);
        session.SetClipFormat(ClipFormat.Gif);
        session.OpenClipSheet();
        var runner = new FakeClipProcessRunner();

        var result = session.RunClipSave(runner);

        Assert.True(result.Saved);
        Assert.False(session.Shell.Clip.Open);
        Assert.Equal("드라마_000012-000020.gif", Path.GetFileName(result.Path));
        Assert.Equal(ClipBannerKind.Info, session.Shell.ClipBanner.Kind);
        Assert.Equal($"저장됨 · 드라마_000012-000020.gif · {PathDisplay.Shorten(Path.GetDirectoryName(result.Path))}", session.Shell.ClipBanner.Text);
        Assert.True(session.Shell.ClipBanner.HasFolderLink);
        Assert.Equal(Path.GetDirectoryName(result.Path), session.Shell.ClipBanner.FolderPath);
        session.OpenClipSheet();
        Assert.False(session.Shell.ClipBanner.Visible);
        Assert.False(session.Shell.ClipBanner.HasFolderLink);
        Assert.Contains("-vf", runner.LastArguments);
        Assert.Contains(runner.LastArguments, value => value.Contains("palettegen=max_colors=256", StringComparison.Ordinal));
        Assert.True(File.Exists(result.Path!));
    }

    [Fact]
    public void Short_range_and_missing_media_stay_on_the_sheet()
    {
        using var workspace = new TempWorkspace();
        var empty = new PlaybackSession(new FakeMediaEngine(), workspace.Data);
        empty.OpenClipSheet();
        var missing = empty.RunClipSave(new FakeClipProcessRunner());
        Assert.False(missing.Saved);
        Assert.Equal(UiCopy.ClipNoMedia, missing.Banner);
        Assert.True(empty.Shell.Clip.Open);

        var video = workspace.File("short.mkv", [1]);
        var engine = new FakeMediaEngine { Duration = 30 };
        var session = new PlaybackSession(engine, workspace.Data);
        session.Open(video);
        session.SeekAbsolute(10);
        session.SetInMark();
        session.SeekAbsolute(10.4);
        session.SetOutMark();
        session.OpenClipSheet();
        Assert.False(session.Shell.Clip.CanSave);
        var tooShort = session.RunClipSave(new FakeClipProcessRunner());
        Assert.False(tooShort.Saved);
        Assert.Equal(UiCopy.ClipTooShort, tooShort.Banner);
        Assert.True(session.Shell.Clip.Open);
    }

    [Fact]
    public void Missing_ffmpeg_keeps_the_sheet_open()
    {
        using var workspace = new TempWorkspace();
        var video = workspace.File("show.mkv", [1]);
        var engine = new FakeMediaEngine { Duration = 40 };
        var session = new PlaybackSession(engine, workspace.Data);
        session.Open(video);
        session.SetInMark();
        session.SeekAbsolute(12);
        session.SetOutMark();
        session.SetClipFolder(Path.Combine(workspace.Root, "out"));
        session.OpenClipSheet();
        var result = session.RunClipSave(new FakeClipProcessRunner { Executable = null });
        Assert.False(result.Saved);
        Assert.Equal(UiCopy.ClipFfmpegMissing, result.Banner);
        Assert.True(session.Shell.Clip.Open);
    }

    private static string ReadRepoFile(string relative)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, relative);
            if (File.Exists(candidate))
            {
                return File.ReadAllText(candidate);
            }

            dir = dir.Parent;
        }

        throw new FileNotFoundException(relative);
    }

    private static string SliceBetween(string text, string start, string end)
    {
        var from = text.IndexOf(start, StringComparison.Ordinal);
        Assert.True(from >= 0, start);
        var until = text.IndexOf(end, from, StringComparison.Ordinal);
        Assert.True(until > from, end);
        return text[from..until];
    }
}

internal sealed class FakeClipProcessRunner : IClipProcessRunner
{
    public string? Executable { get; set; } = "ffmpeg";
    public bool Succeed { get; set; } = true;
    public string Stderr { get; set; } = "";
    public List<string> LastArguments { get; } = [];

    public ClipProcessResult Run(string executable, IReadOnlyList<string> arguments)
    {
        _ = executable;
        if (arguments.Count > 0 && arguments[0] == "-hide_banner")
        {
            // The length probe after a save is not the save itself.
            return new ClipProcessResult(false, 1, Stderr);
        }

        LastArguments.Clear();
        LastArguments.AddRange(arguments);
        var output = arguments.Count > 0 ? arguments[^1] : null;
        if (Succeed && output is not null)
        {
            var dir = Path.GetDirectoryName(output);
            if (!string.IsNullOrWhiteSpace(dir))
            {
                Directory.CreateDirectory(dir);
            }

            File.WriteAllBytes(output, [1]);
        }

        return Succeed
            ? new ClipProcessResult(true, 0, Stderr)
            : new ClipProcessResult(false, 1, "fail");
    }
}

public class ClipSaveSafetyTests
{
    [Fact]
    public void A_saved_clip_never_replaces_a_file_that_is_already_there()
    {
        using var workspace = new TempWorkspace();
        var first = Path.Combine(workspace.Root, "show_000005-000015.mp4");
        Assert.Equal(first, ClipSave.UniquePath(first));

        File.WriteAllBytes(first, [1]);
        var second = ClipSave.UniquePath(first);
        Assert.Equal(Path.Combine(workspace.Root, "show_000005-000015 (2).mp4"), second);

        File.WriteAllBytes(second, [2]);
        Assert.Equal(Path.Combine(workspace.Root, "show_000005-000015 (3).mp4"), ClipSave.UniquePath(first));
    }

    [Fact]
    public void When_every_numbered_name_is_taken_the_save_still_gets_a_name_nobody_has()
    {
        using var workspace = new TempWorkspace();
        var first = Path.Combine(workspace.Root, "clip.mp4");
        File.WriteAllBytes(first, [1]);
        for (var n = 2; n < 1000; n++)
        {
            File.WriteAllBytes(Path.Combine(workspace.Root, $"clip ({n}).mp4"), [1]);
        }

        var unique = ClipSave.UniquePath(first);

        Assert.NotEqual(first, unique);
        Assert.False(File.Exists(unique));
        Assert.Equal(Path.GetDirectoryName(first), Path.GetDirectoryName(unique));
        Assert.EndsWith(".mp4", unique, StringComparison.Ordinal);
    }

    [Fact]
    public void A_failed_or_timed_out_save_removes_the_file_ffmpeg_left_half_written()
    {
        using var workspace = new TempWorkspace();
        var video = workspace.File("show.mkv", [1]);
        var job = new ClipJob(video, "show", Path.Combine(workspace.Root, "clips"), 5, 15, ClipFormat.Exact, null, false);
        var runner = new HalfWritingRunner();

        var result = ClipSave.Run(job, runner);

        Assert.False(result.Saved);
        Assert.NotNull(runner.Written);
        Assert.False(File.Exists(runner.Written), "the truncated file must not stay in the clip folder");
    }

    [Fact]
    public void A_cancelled_save_says_so_removes_its_file_and_keeps_the_sheet_open()
    {
        using var workspace = new TempWorkspace();
        var session = new PlaybackSession(new FakeMediaEngine { Duration = 100 }, workspace.Data);
        session.Open(workspace.File("show.mkv", [1]));
        session.SetClipFolder(Path.Combine(workspace.Root, "clips"));
        session.OpenClipSheet();
        var job = session.PrepareClipSave(out _)!;
        var runner = new HalfWritingRunner();
        session.FinishClipSave(job, ClipSave.Run(job, runner), cancelled: true);

        Assert.False(File.Exists(runner.Written));
        Assert.Equal(UiCopy.ClipSaveCancelled, session.Shell.ClipBanner.Text);
        Assert.Equal(ClipBannerKind.Info, session.Shell.ClipBanner.Kind);
        Assert.True(session.Shell.Clip.Open);

        // Esc a moment too late: the file is complete, so it is reported as saved.
        session.FinishClipSave(job, ClipSave.Run(job, new FakeClipProcessRunner()), cancelled: true);
        Assert.Contains("저장됨", session.Shell.ClipBanner.Text, StringComparison.Ordinal);
    }

    private sealed class HalfWritingRunner : IClipProcessRunner
    {
        public string? Executable => "ffmpeg";

        public string? Written { get; private set; }

        public ClipProcessResult Run(string executable, IReadOnlyList<string> arguments)
        {
            _ = executable;
            Written = arguments[^1];
            File.WriteAllBytes(Written, [1, 2, 3]);
            return new ClipProcessResult(false, -1, "ffmpeg timed out");
        }
    }

    [Fact]
    public void The_window_runs_ffmpeg_off_the_ui_thread_and_drains_its_pipes()
    {
        var window = RepoSources.Read(Path.Combine("src", "VideoPlayer.App", "MainWindow.Clip.cs"));
        Assert.Contains("var run = Task.Run(() => ClipSave.Run(job, runner));", window, StringComparison.Ordinal);
        Assert.Contains("var result = await run;", window, StringComparison.Ordinal);
        Assert.Contains("PrepareClipSave", window, StringComparison.Ordinal);

        var runner = RepoSources.Read(Path.Combine("src", "VideoPlayer.App", "Clip", "FfmpegClipRunner.cs"));
        Assert.Contains("ReadToEndAsync", runner, StringComparison.Ordinal);
        Assert.True(
            runner.IndexOf("ReadToEndAsync", StringComparison.Ordinal) < runner.IndexOf("WaitForExit", StringComparison.Ordinal),
            "the pipes must be read before waiting for the process");
    }

    // Answers: do the timers of the app come in time while a program runs? Measured with four cores: a wait of 1.2 seconds took 12 to 23 seconds.
    [Fact]
    public void A_running_program_leaves_threads_for_everything_else()
    {
        ToolProcess.MakeRoom();
        ThreadPool.GetMinThreads(out var workers, out _);
        Assert.True(workers >= ToolProcess.PoolThreads);

        var start = RepoSources.Read(Path.Combine("src", "VideoPlayer.App", "App.xaml.cs"));
        Assert.Contains("        ToolProcess.MakeRoom();", start, StringComparison.Ordinal);
    }

    [Fact]
    public void Encoding_and_speech_recognition_let_the_player_go_first()
    {
        // They take every core there is, and the video goes on meanwhile.
        var clip = RepoSources.Read(Path.Combine("src", "VideoPlayer.App", "Clip", "FfmpegClipRunner.cs"));
        Assert.Contains("ToolProcess.BehindThePlayer(process);", clip, StringComparison.Ordinal);
        var tools = RepoSources.Read(Path.Combine("src", "VideoPlayer.Core", "Summary", "ToolProcess.cs"));
        Assert.Contains("        BehindThePlayer(process);", tools, StringComparison.Ordinal);
        Assert.Contains("process.PriorityClass = ProcessPriorityClass.BelowNormal;", tools, StringComparison.Ordinal);
    }
}
