using VideoPlayer.Core.Capture;
using VideoPlayer.Core.Library;
using VideoPlayer.Core.Playback;
using VideoPlayer.Core.Shell;

namespace VideoPlayer.Tests;

public class StillFrameCaptureTests
{
    [Fact]
    public void Sheet_defaults_and_tokens_match_confirmed_capture()
    {
        var sheet = PlayerShell.Boot().Capture;
        Assert.False(sheet.Open);
        Assert.Equal(1, sheet.Count);
        Assert.Equal(1, sheet.IntervalFrames);
        Assert.Equal(CaptureFormat.Png, sheet.Format);
        Assert.Equal(new[] { CaptureFormat.Png, CaptureFormat.Jpg, CaptureFormat.Webp }, sheet.Formats);
        Assert.Equal("사진", StillFrameCapture.PicturesLabel);
        Assert.Equal("사진", sheet.FolderLabel);
        Assert.Equal("1–999장", sheet.CountRange);
        Assert.Equal("1프레임", sheet.IntervalText);
        Assert.Equal("캡처", sheet.Title);
        Assert.Equal(UiCopy.Capture, sheet.Title);
        Assert.DoesNotContain("still frames", sheet.Title, StringComparison.OrdinalIgnoreCase);
        Assert.False(sheet.HasQualityControls);
        Assert.Equal("현재 위치부터\n캡처 중 일시정지", sheet.Footer);
        Assert.Equal("시작", sheet.StartLabel);
        Assert.Equal("취소", sheet.CancelLabel);
        Assert.Equal("변경", sheet.ChangeFolderLabel);
        Assert.Equal("#1C1C1E", sheet.PanelColor);
        Assert.Equal("#D1D1D6", sheet.StartColor);
        Assert.Equal(SkinA.Panel, sheet.PanelColor);
        Assert.Equal(SkinA.Accent, sheet.StartColor);
        Assert.Equal(8, sheet.PanelRadius);
        Assert.Equal(4, sheet.StartRadius);
        Assert.True(sheet.StillFramesOnly);
        Assert.True(SkinA.NoEmoji);
        Assert.Equal("캡처", UiCopy.Capture);
        Assert.Equal("Ctrl+Shift+C", UiCopy.CaptureShortcut);
        Assert.Equal(90, StillFrameCapture.JpegQuality);
        Assert.Equal(80, StillFrameCapture.WebpQuality);
        Assert.Equal("영상이 끝나 8장 중 3장만 저장했습니다.", StillFrameCapture.EofBanner(8, 3));
    }

    [Fact]
    public void Transport_order_has_no_capture_sheet_control()
    {
        var order = PlayerShell.Boot().Transport.Order;
        Assert.Equal(
            new[]
            {
                TransportControl.Rewind,
                TransportControl.PlayPause,
                TransportControl.Stop,

                TransportControl.FastForward,
                TransportControl.Seek,
                TransportControl.Volume,
                TransportControl.Time,
                TransportControl.Hamburger
            },
            order);
        Assert.Equal(8, order.Count);
        Assert.DoesNotContain("Capture", Enum.GetNames<TransportControl>());
        Assert.DoesNotContain("Camera", Enum.GetNames<TransportControl>());
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 1)]
    [InlineData(999, 999)]
    [InlineData(1000, 999)]
    [InlineData(-4, 1)]
    public void Count_clamps_to_one_through_999(int input, int expected)
        => Assert.Equal(expected, StillFrameCapture.ClampCount(input));

    [Fact]
    public void Confirm_starts_at_sixty()
    {
        Assert.False(StillFrameCapture.NeedsConfirm(1));
        Assert.False(StillFrameCapture.NeedsConfirm(59));
        Assert.True(StillFrameCapture.NeedsConfirm(60));
        Assert.True(StillFrameCapture.NeedsConfirm(999));
        Assert.True(PlayerShell.Boot().Capture is { Count: 1, NeedsConfirm: false });
        var sheet = PlayerShell.Boot().Capture;
        sheet.Count = 60;
        Assert.True(sheet.NeedsConfirm);
        Assert.Equal("{0}장을 캡처합니다. 계속할까요?", UiCopy.CaptureConfirm);
    }

    [Fact]
    public void Filename_is_stem_hhmmss_index_and_extension()
    {
        var at = TimeSpan.Parse("00:12:04");
        Assert.Equal("lighthouse_001204_0001.png", StillFrameCapture.FileName("lighthouse", at, 1, CaptureFormat.Png));
        Assert.Equal("lighthouse_001204_0002.jpg", StillFrameCapture.FileName("lighthouse", at, 2, CaptureFormat.Jpg));
        Assert.Equal("show_000000_0001.webp", StillFrameCapture.FileName("show", TimeSpan.Zero, 1, CaptureFormat.Webp));
        Assert.Equal("safe_name_000010_0001.png", StillFrameCapture.FileName("safe/name", TimeSpan.FromSeconds(10), 1, CaptureFormat.Png));
        Assert.Equal("png", CaptureFormats.Extension(CaptureFormat.Png));
        Assert.Equal("jpg", CaptureFormats.Extension(CaptureFormat.Jpg));
        Assert.Equal("webp", CaptureFormats.Extension(CaptureFormat.Webp));
        Assert.Equal(CaptureFormat.Png, CaptureFormats.Parse(null));
        Assert.Equal(90, CaptureFormats.Quality(CaptureFormat.Jpg));
        Assert.Equal(80, CaptureFormats.Quality(CaptureFormat.Webp));
    }

    [Fact]
    public void Folder_label_is_pictures_until_changed()
    {
        Assert.Equal("사진", StillFrameCapture.FolderLabel(StillFrameCapture.DefaultFolderPath()));
        using var workspace = new TempWorkspace();
        var other = Path.Combine(workspace.Root, "Stills");
        Directory.CreateDirectory(other);
        Assert.Equal("Stills", StillFrameCapture.FolderLabel(other));
    }

    [Fact]
    public void Capture_pauses_and_starts_from_current_position()
    {
        using var workspace = new TempWorkspace();
        var video = workspace.File("lighthouse.mkv", [1]);
        var dest = Path.Combine(workspace.Root, "out");
        var engine = new FakeMediaEngine { Duration = 20 * 60 };
        var session = new PlaybackSession(engine, workspace.Data);
        session.Open(video);
        Assert.False(engine.IsPaused);
        session.SeekAbsolute(12 * 60 + 4);
        session.SetCaptureFolder(dest);
        session.Shell.Capture.Count = 1;
        session.Shell.Capture.Format = CaptureFormat.Png;

        var result = session.RunStillCapture();

        Assert.True(result.Paused);
        Assert.True(engine.IsPaused);
        Assert.False(session.Shell.Capture.Open);
        Assert.Equal(1, result.Saved);
        Assert.False(result.HitEnd);
        Assert.Equal("", result.Banner);
        Assert.Equal(CaptureBannerKind.Info, session.Shell.CaptureBanner.Kind);
        Assert.Equal($"1장 저장됨 · {PathDisplay.Shorten(session.Shell.Capture.FolderPath)}", session.Shell.CaptureBanner.Text);
        Assert.True(session.Shell.CaptureBanner.HasFolderLink);
        Assert.Equal(session.Shell.Capture.FolderPath, session.Shell.CaptureBanner.FolderPath);
        session.OpenCaptureSheet();
        Assert.False(session.Shell.CaptureBanner.Visible);
        Assert.False(session.Shell.CaptureBanner.HasFolderLink);
        Assert.Single(engine.CapturedPaths);
        Assert.Equal("lighthouse_001204_0001.png", Path.GetFileName(engine.CapturedPaths[0]));
        Assert.True(File.Exists(engine.CapturedPaths[0]));
        Assert.Equal(12 * 60 + 4, engine.Position, 3);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_running_capture_shows_progress_and_stops_on_cancel_or_when_another_video_opens(bool openAnother)
    {
        using var workspace = new TempWorkspace();
        var video = workspace.File("clip.mp4", [1]);
        var other = workspace.File("other.mp4", [1, 2]);
        var engine = new FakeMediaEngine { Duration = 100, FrameDuration = 0.1 };
        var session = new PlaybackSession(engine, workspace.Data);
        session.Open(video);
        // A folder that is not there is not used: the run would write into the real picture folder of this PC.
        session.SetCaptureFolder(Directory.CreateDirectory(Path.Combine(workspace.Root, "frames")).FullName);
        session.OpenCaptureSheet();
        session.Shell.Capture.Count = 50;
        var seen = new List<string>();

        var result = await session.RunStillCaptureAsync(() =>
        {
            Assert.True(session.IsCapturing);
            Assert.False(session.Shell.Capture.Open);
            seen.Add(session.Shell.CaptureBanner.Text);
            Assert.Equal(0, session.RotateQuarterTurn());
            session.SkipForward();
            Assert.Equal("", session.Shell.OverlaySkip);
            if (seen.Count == 3)
            {
                if (openAnother)
                {
                    session.Open(other);
                }
                else
                {
                    session.CancelCapture();
                }
            }

            return ValueTask.CompletedTask;
        });

        Assert.Equal(string.Format(UiCopy.CaptureRunning, 1, 50), seen[0]);
        Assert.True(result.Cancelled);
        Assert.Equal(3, result.Saved);
        Assert.All(result.Files, path => Assert.True(File.Exists(path)));
        Assert.False(session.IsCapturing);
        Assert.Equal(string.Format(UiCopy.CaptureCancelled, 3), session.Shell.CaptureBanner.Text);
        Assert.Equal(openAnother ? other : video, session.Current?.Path);
        Assert.Equal(!openAnother, engine.IsPaused);
        if (openAnother)
        {
            Assert.Equal(0, engine.Position, 6);
        }
    }

    [Fact]
    public void Interval_steps_n_frames_between_stills()
    {
        using var workspace = new TempWorkspace();
        var video = workspace.File("clip.mp4", [1]);
        var dest = Path.Combine(workspace.Root, "frames");
        var engine = new FakeMediaEngine { Duration = 10, FrameDuration = 0.1 };
        var session = new PlaybackSession(engine, workspace.Data);
        session.Open(video);
        session.SeekAbsolute(1.0);
        session.SetCaptureFolder(dest);
        session.Shell.Capture.Count = 3;
        session.Shell.Capture.IntervalFrames = 2;
        session.Shell.Capture.Format = CaptureFormat.Jpg;

        var result = session.RunStillCapture();

        Assert.Equal(3, result.Saved);
        Assert.Equal(1.0 + (2 * 0.1) + (2 * 0.1), engine.Position, 6);
        Assert.Equal("clip_000001_0001.jpg", Path.GetFileName(result.Files[0]));
        Assert.Equal("clip_000001_0002.jpg", Path.GetFileName(result.Files[1]));
        Assert.Equal("clip_000001_0003.jpg", Path.GetFileName(result.Files[2]));
        Assert.All(result.Files, path => Assert.EndsWith(".jpg", path, StringComparison.Ordinal));
    }

    [Fact]
    public void Eof_saves_what_is_possible_and_shows_info_banner()
    {
        using var workspace = new TempWorkspace();
        var video = workspace.File("end.mkv", [1]);
        var dest = Directory.CreateDirectory(Path.Combine(workspace.Root, "tail")).FullName;
        var engine = new FakeMediaEngine { Duration = 1.0, FrameDuration = 0.25 };
        var session = new PlaybackSession(engine, workspace.Data);
        session.Open(video);
        session.SeekAbsolute(0.5);
        session.SetCaptureFolder(dest);
        session.Shell.Capture.Count = 8;
        session.OpenCaptureSheet();
        Assert.True(session.Shell.Capture.Open);

        var result = session.RunStillCapture();

        Assert.True(result.HitEnd);
        Assert.True(result.Saved < 8);
        Assert.True(result.Saved >= 1);
        Assert.Equal(CaptureBannerKind.Info, result.BannerKind);
        Assert.Equal(StillFrameCapture.EofBanner(8, result.Saved), result.Banner);
        Assert.True(session.Shell.CaptureBanner.Visible);
        // The pictures that were saved are one press away here too, not only after a full run.
        Assert.Equal(Path.GetFullPath(dest), Path.GetFullPath(session.Shell.CaptureBanner.FolderPath!));
        Assert.Equal(CaptureBannerKind.Info, session.Shell.CaptureBanner.Kind);
        Assert.Equal(result.Banner, session.Shell.CaptureBanner.Text);
        Assert.False(session.Shell.Capture.Open);
        Assert.True(engine.IsPaused);
    }

    [Fact]
    public void Screenshot_failure_keeps_saved_frames_and_failure_banner()
    {
        using var workspace = new TempWorkspace();
        var video = workspace.File("fail.mkv", [1]);
        var dest = Path.Combine(workspace.Root, "partial");
        var engine = new FakeMediaEngine { Duration = 20 };
        var session = new PlaybackSession(engine, workspace.Data);
        session.Open(video);
        session.SetCaptureFolder(dest);
        session.Shell.Capture.Count = 3;
        engine.FailScreenshot = true;

        var result = session.RunStillCapture();

        Assert.Equal(0, result.Saved);
        Assert.Equal(CaptureBannerKind.Failure, result.BannerKind);
        Assert.Equal(UiCopy.CaptureSaveFailed, result.Banner);
        Assert.True(session.Shell.CaptureBanner.Visible);
        Assert.Equal(CaptureBannerKind.Failure, session.Shell.CaptureBanner.Kind);
        Assert.Null(session.Shell.CaptureBanner.FolderPath);
    }

    /// <summary>"저장할 수 없습니다." alone left the viewer with nothing to try.</summary>
    [Fact]
    public void Every_failed_save_says_what_to_look_at()
    {
        foreach (var text in new[] { UiCopy.CaptureSaveFailed, UiCopy.SnapshotFailed, UiCopy.ClipSaveFailed, UiCopy.ClipEncodeFailed, string.Format(UiCopy.CapturePartialFailBanner, 2, 5) })
        {
            Assert.Contains("남은 공간", text, StringComparison.Ordinal);
        }

        Assert.StartsWith("캡처를 마치지 못했습니다. 5장 중 2장 저장됨", string.Format(UiCopy.CapturePartialFailBanner, 2, 5), StringComparison.Ordinal);
    }

    [Fact]
    public void The_folder_is_called_as_Windows_calls_it_and_stays_the_real_one()
    {
        Assert.Equal("사진", StillFrameCapture.FolderLabel(StillFrameCapture.DefaultFolderPath()));
        Assert.EndsWith("Pictures", StillFrameCapture.DefaultFolderPath().TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void No_media_shows_failure_banner()
    {
        using var workspace = new TempWorkspace();
        var session = new PlaybackSession(new FakeMediaEngine(), workspace.Data);
        session.OpenCaptureSheet();
        var result = session.RunStillCapture();
        Assert.Equal(0, result.Saved);
        Assert.Equal(UiCopy.CaptureNoMedia, result.Banner);
        Assert.Equal(CaptureBannerKind.Failure, session.Shell.CaptureBanner.Kind);
        Assert.True(session.Shell.Capture.Open);
    }

    [Fact]
    public void Remote_folder_is_rejected()
    {
        using var workspace = new TempWorkspace();
        var session = new PlaybackSession(new FakeMediaEngine(), workspace.Data);
        Assert.False(session.SetCaptureFolder("https://example.com/stills"));
        Assert.False(session.SetCaptureFolder(@"\\server\stills"));
        Assert.Equal("사진", session.Shell.Capture.FolderLabel);
    }

    [Fact]
    public void Folder_defaults_to_last_used_or_pictures()
    {
        using var workspace = new TempWorkspace();
        var video = workspace.File("clip.mkv", [1]);
        var dest = Path.Combine(workspace.Root, "Stills");
        Directory.CreateDirectory(dest);
        var engine = new FakeMediaEngine { Duration = 40 };
        var session = new PlaybackSession(engine, workspace.Data);
        session.Open(video);
        Assert.Equal("사진", session.Shell.Capture.FolderLabel);

        Assert.True(session.SetCaptureFolder(dest));
        var settingsPath = Path.Combine(workspace.Data, AppSettings.FileName);
        Assert.True(File.Exists(settingsPath));
        Assert.Contains("captureFolder", File.ReadAllText(settingsPath), StringComparison.Ordinal);
        Assert.Equal("Stills", session.Shell.Capture.FolderLabel);

        var reopened = new PlaybackSession(new FakeMediaEngine { Duration = 40 }, workspace.Data);
        Assert.Equal(Path.GetFullPath(dest), Path.GetFullPath(reopened.Shell.Capture.FolderPath));
        Assert.Equal("Stills", reopened.Shell.Capture.FolderLabel);

        Directory.Delete(dest);
        var missing = new PlaybackSession(new FakeMediaEngine { Duration = 40 }, workspace.Data);
        Assert.Equal("사진", missing.Shell.Capture.FolderLabel);
        Assert.Equal(StillFrameCapture.DefaultFolderPath(), missing.Shell.Capture.FolderPath);
    }

    [Fact]
    public void Tick_does_not_auto_next_while_capturing()
    {
        using var workspace = new TempWorkspace();
        var season = Path.Combine(workspace.Root, "S01");
        Directory.CreateDirectory(season);
        var first = Path.Combine(season, "S01E01.mkv");
        var second = Path.Combine(season, "S01E02.mkv");
        File.WriteAllBytes(first, [1]);
        File.WriteAllBytes(second, [2]);
        var engine = new FakeMediaEngine { Duration = 1.0, FrameDuration = 0.05 };
        var session = new PlaybackSession(engine, workspace.Data);
        session.OpenSeriesFolder(workspace.Root);
        session.Open(first);
        engine.Seek(1.0);
        session.SetCaptureFolder(Path.Combine(workspace.Root, "cap"));
        session.Shell.Capture.Count = 2;

        var result = session.RunStillCapture();
        Assert.True(result.Saved >= 1);
        Assert.EndsWith("S01E01.mkv", session.Current!.Value.Path);
        session.Tick(DateTimeOffset.Parse("2026-01-01T00:00:00Z"));
        Assert.EndsWith("S01E01.mkv", session.Current.Value.Path);
    }
}

public class ContinuousCaptureTests
{
    // Seen with the real libmpv: five frames asked, one saved, and "5장 중 1장" on a video that was nowhere near its end.
    // mpv's frame-step returns before the new frame (and time-pos) arrives, and the capture loop took the unchanged position for the end.
    [Fact]
    public void The_mpv_frame_step_waits_for_the_new_frame_but_not_at_the_first_or_last_frame()
    {
        var engine = RepoSources.Read("src/VideoPlayer.App/Playback/MpvMediaEngine.cs");
        var step = engine[engine.IndexOf("public void FrameStep(int direction)", StringComparison.Ordinal)..];
        step = step[..step.IndexOf("public bool ScreenshotToFile", StringComparison.Ordinal)];

        Assert.Contains("var before = ReadDouble(\"time-pos\");", step, StringComparison.Ordinal);
        Assert.Contains("WaitForFrameToChange(before, direction);", step, StringComparison.Ordinal);
        Assert.Contains("Math.Abs(ReadDouble(\"time-pos\") - before) > 1e-9", step, StringComparison.Ordinal);
        Assert.Contains("var atEdge = direction >= 0 ? duration > 0 && before >= duration - 0.001 : before <= 0.001;", step, StringComparison.Ordinal);
        Assert.Contains("FrameStepWait", step, StringComparison.Ordinal);
    }

    [Fact]
    public void Capturing_the_same_moment_again_keeps_the_first_picture()
    {
        var engine = new FakeMediaEngine();
        engine.Open("clip.mkv", true);
        engine.Seek(2);
        var folder = Path.Combine(Path.GetTempPath(), "ieseo-cap-" + Guid.NewGuid().ToString("N"));
        try
        {
            var job = new CaptureJob("clip", folder, 1, 1, CaptureFormat.Png);
            var first = StillFrameCapture.Run(engine, job).Files[0];
            var second = StillFrameCapture.Run(engine, job).Files[0];

            Assert.NotEqual(first, second);
            Assert.Equal(2, Directory.GetFiles(folder).Length);
        }
        finally
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, true);
            }
        }
    }

    [Fact]
    public void A_run_over_a_steady_engine_saves_every_requested_frame_at_the_chosen_interval()
    {
        var engine = new FakeMediaEngine { FrameDuration = 0.5 };
        engine.Open("clip.mkv", true);
        engine.Seek(2);
        var folder = Path.Combine(Path.GetTempPath(), "ieseo-cap-" + Guid.NewGuid().ToString("N"));
        try
        {
            var result = StillFrameCapture.Run(engine, new CaptureJob("clip", folder, 5, 3, CaptureFormat.Png));
            Assert.Equal(5, result.Saved);
            Assert.False(result.HitEnd);
            Assert.Equal(2 + 4 * 3 * 0.5, engine.Position, 6);
            Assert.Equal(5, engine.CapturedPaths.Distinct().Count());
        }
        finally
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, true);
            }
        }
    }
}
