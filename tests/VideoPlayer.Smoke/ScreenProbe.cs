using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Threading;
using VideoPlayer.Core.Playback;
using VideoPlayer.Core.Shell;
using VideoPlayer.Core.Summary;
using Controls = System.Windows.Controls;

namespace VideoPlayer.Smoke;

/// <summary>
/// Opens the real application, puts it in each state a person meets and saves what the screen shows as PNG files, for a design review.
/// It answers "what does this screen look like" on an SDR runner at 100%, 125%, 150% and 175% scale. The pictures are looked at, not compared; the run
/// fails only when a step throws or one of its few behaviour checks does. Started by IESEO_SHOTS=&lt;folder&gt;; IESEO_SHOTS_MEDIA holds the clips.
/// </summary>
internal static partial class ScreenProbe
{
    private static readonly List<string> Problems = [];
    private static readonly Stopwatch Clock = Stopwatch.StartNew();
    private static string _out = "";
    private static string _media = "";
    private static System.Windows.Window _window = null!;
    private static PlaybackSession _session = null!;

    public static int Run(string output)
    {
        _out = Directory.CreateDirectory(output).FullName;
        _media = Environment.GetEnvironmentVariable("IESEO_SHOTS_MEDIA") ?? "";
        var data = Directory.CreateTempSubdirectory("ieseo-shots-").FullName;
        Environment.SetEnvironmentVariable("IESEO_DATA_DIR", data);
        Environment.SetEnvironmentVariable("IESEO_SKIP_STARTUP_SHEET", "1");

        var app = new VideoPlayer.App.App();
        var caught = new HashSet<string>();
        app.DispatcherUnhandledException += (_, e) =>
        {
            // The app writes it down and goes on. Here it would pass unseen, or come back for ever when a layout pass throws. The whole text goes
            // out at once, because a window that hangs does not get to the list of problems.
            if (!_errorsWanted && caught.Add(e.Exception.Message))
            {
                Console.WriteLine(e.Exception);
                Problems.Add("the app caught an error: " + e.Exception.Message);
            }
        };
        app.Startup += (_, _) => app.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(async () =>
        {
            try
            {
                _window = app.MainWindow!;
                _session = (PlaybackSession)_window.GetType().GetField("_session", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(_window)!;
                await Tour();
            }
            catch (Exception ex)
            {
                Problems.Add("tour stopped: " + ex);
            }

            _window.Close();
        }));
        app.Run();

        foreach (var problem in Problems)
        {
            Console.WriteLine("FAIL: screens: " + problem);
        }

        TellWaits();
        var count = Directory.GetFiles(_out, "*.png").Length;
        Console.WriteLine($"SCREENS: {count} pictures, {Problems.Count} problems");
        return Problems.Count == 0 && count > 0 ? 0 : 1;
    }

    private static async Task Tour()
    {
        var first = Path.Combine(_media, "봄날의 기록 S01E01 첫 만남.mp4");
        var bright = Path.Combine(_media, "봄날의 기록 S01E03 돌아오는 길.mp4");
        FirstWindow();
        await Front();
        WatchTheClock();
        await Step("start", async () =>
        {
            await Shot("01-start");
            await PointerOn(Find("EmptyOpenFileButton"));
            await Shot("02-start-hover");
            Size(960, 600);
            await Shot("03-start-small");
            Size(1280, 800);
        });

        await Step("playing", async () =>
        {
            var opening = Stopwatch.StartNew();
            Open(first);
            Console.WriteLine($"         opening the first video held the window for {opening.ElapsedMilliseconds} ms");
            TellWaits();
            await Wait(2500);
            await Pointer(0.5, 0.5);
            await Shot("04-playing");
            ResizesFromTheEdgesOfThePicture();
            HasTheSizeForTheScale();
            await PointerOn(Find("SeekSlider"), 0.4);
            await Shot("05-hover-seek");
        });
        await Step("dragging the seek bar", async () =>
        {
            Native.mouse_event(2, 0, 0, 0, 0);
            await PointerOn(Find("SeekSlider"), 0.7);
            await Shot("06-drag-seek");
            Native.mouse_event(4, 0, 0, 0, 0);
            await Wait(300);
        });
        await Step("paused", async () =>
        {
            if (!_session.Shell.IsPaused)
            {
                Click("PlayButton");
            }

            await Pointer(0.5, 0.5);
            await Shot("07-paused");
        });
        await Step("marks, repeat, speed", async () =>
        {
            await Seek(6);
            Click("RangeStartButton");
            await Seek(20);
            Click("RangeEndButton");
            Click("LoopPlaybackButton");
            _session.SetSpeed(1.25);
            await Shot("08-range-repeat-speed");
        });
        await Step("keyboard focus", async () =>
        {
            foreach (var name in new[] { "09-focus-1", "09-focus-2" })
            {
                for (var i = 0; i < 6; i++)
                {
                    Key(0x09);
                    await Wait(120);
                }

                await Shot(name);
            }

            Key(0x1B);
        });

        await Step("quick menu", async () =>
        {
            Click("QuickMenuButton");
            await Shot("10-quick-menu");
            var close = QuickButton("CloseButton");
            await PointerOn(close);
            await Shot("10-quick-menu-close");
            await Pointer(0.5, 0.5);
            for (var i = 0; i < 10 && !close.IsKeyboardFocused; i++)
            {
                Key(0x09);
                await Wait(80);
            }

            await Shot("10-quick-menu-close-focus");
            if (!close.IsKeyboardFocused)
            {
                Problems.Add("Tab does not reach the close button of the quick menu");
            }

            Key(0x1B);
            await Wait(300);

            // The panel opens over the folder page and leaves it there. A ratio goes back to the picture and ends 채우기, which has none.
            Call("ShowSeriesPage");
            Click("QuickMenuButton");
            await Shot("10-quick-menu-folder-page");
            var kept = Find("SeriesPage").IsVisible;
            _session.SetFitMode(FitModes.Cover);
            Press(QuickButton("AspectRatioTile"));
            await Shot("10-quick-menu-stretched");
            Key(0x28);
            Key(0x0D);
            await Wait(300);
            if (!kept || Find("SeriesPage").IsVisible || _session.FitMode != FitModes.Contain)
            {
                Problems.Add($"화면 비율 from the folder page: page kept {kept}, page still there {Find("SeriesPage").IsVisible}, fit {_session.FitMode}");
                _session.SetFitMode(FitModes.Contain);
            }
        });
        foreach (var (name, tile) in new[] { ("11-quick-subtitles", "SubtitleLanguageTile"), ("12-quick-aspect", "AspectRatioTile"), ("13-quick-adjust", "VideoAdjustmentTile"), ("14-quick-settings", "SettingsTile") })
        {
            await Step(name, async () =>
            {
                Click("QuickMenuButton");
                await Wait(400);
                Press(QuickButton(tile));
                await Shot(name);
                if (tile == "SubtitleLanguageTile")
                {
                    Key(0x28);
                    Key(0x27);
                    await Shot(name + "-list");
                    Key(0x1B);
                }

                Key(0x1B);
                await Wait(300);
            });
        }

        await Step("menu", async () =>
        {
            // 최근 파일 also gets a file that is gone and a name too long for a row.
            foreach (var path in new[] { Path.Combine(_media, "지운_영상 S01E04.mp4"), Directory.GetFiles(_media, "*S01E02*")[0] })
            {
                _session.Recent.TryAdd(path, 1, "h264", "aac");
            }

            Call("OpenStageMenuFromKeyboard");
            await Shot("15-menu");
            var menu = ((Controls.Button)Find("QuickMenuButton")).ContextMenu!;
            CheckDividers(menu, "the menu");
            await PointerOn(menu.Items.OfType<Controls.MenuItem>().First(static item => item.Tag is "saveAs"), 0.3);
            await Shot("15-menu-reason", 1500);
            var files = menu.Items.OfType<Controls.MenuItem>().First(static item => item.Tag is "recent");
            files.IsSubmenuOpen = true;
            await Wait(300);
            await PointerOn((Controls.MenuItem)files.Items[0]);
            await Shot("15-menu-path", 1500);
            files.IsSubmenuOpen = false;
            // Over a row without a tooltip first: a jump onto the video gives the menu no mouse move, and the tooltip stayed in the next pictures.
            await PointerOn(menu.Items.OfType<Controls.MenuItem>().First(static item => item.Tag is "stop"));
            await Pointer(0.05, 0.5);
            foreach (var item in menu.Items.OfType<Controls.MenuItem>().Where(static item => item.HasItems && item.IsEnabled).ToList())
            {
                item.IsSubmenuOpen = true;
                await Shot($"16-submenu-{menu.Items.IndexOf(item):00}");
                CheckDividers(item, $"{item.Tag}");
                item.IsSubmenuOpen = false;
            }

            // More chapters than the screen has room for: Right opens them and Up goes round to the last one, which has to be on the screen.
            var chapters = menu.Items.OfType<Controls.MenuItem>().First(static item => item.Tag is "chapters");
            while (chapters.Items.Count < 80)
            {
                chapters.Items.Add(new Controls.MenuItem { Header = $"챕터 {chapters.Items.Count + 1}" });
            }

            chapters.Focus();
            Key(0x27);
            await Wait(300);
            Key(0x26);
            await Shot("17-submenu-long");
            var last = (Controls.MenuItem)chapters.Items[^1];
            if (!last.IsVisible || last.PointToScreen(new System.Windows.Point(0, last.ActualHeight)).Y > System.Windows.Forms.SystemInformation.VirtualScreen.Bottom)
            {
                Problems.Add("the last row of a submenu longer than the screen cannot be reached with the keyboard");
            }

            await PointerOn(last);
            Native.mouse_event(0x800, 0, 0, 360, 0);
            await Shot("17-submenu-long-wheel");
            menu.IsOpen = false;
            await Wait(300);

            // With no recent files the list says so and has nothing to empty.
            _session.ClearRecentFiles();
            Call("OpenStageMenuFromKeyboard");
            await Wait(300);
            files.IsSubmenuOpen = true;
            await Shot("16-submenu-recent-empty");
            menu.IsOpen = false;
            await Wait(300);
        });

        await Step("clip sheet", async () =>
        {
            Click("ClipSaveMenu_Click");
            await Shot("20-clip-sheet");
            RequireDrawn("ClipSheet");
            await MousePress("ClipFormatGif");
            Key(0x09);
            await Wait(200);
            // Tab enters the sheet only from the player: the chip has to have given the keyboard back.
            if (_session.Shell.Clip.Format != VideoPlayer.Core.Clip.ClipFormat.Gif || !Find("ClipMarkStartButton").IsKeyboardFocused)
            {
                Problems.Add($"a press on gif chose {_session.Shell.Clip.Format}, and Tab then went to {KeyboardAt()}");
            }

            await MousePress("ClipPingPongToggle");
            await Shot("21-clip-sheet-ping-pong");
            await MousePress("ClipPingPongToggle");
            await Pointer(0.05, 0.5);
            await Shot("21-clip-sheet-gif");
            await MousePress("ClipCancelButton");
            RequireClosed("구간 저장", _session.Shell.Clip.Open);
        });
        await Step("capture sheet", async () =>
        {
            Click("CaptureMenu_Click");
            await Shot("22-capture-sheet");
            RequireDrawn("CaptureSheet");
            // The shadow of a sheet takes the pointer as well; it lay over the lower half of the window buttons.
            await PointerOn(Find("MaximizeButton"), 0.5, 0.85);
            if (!Find("MaximizeButton").IsMouseOver)
            {
                Problems.Add("the capture sheet covers the lower part of the maximize button");
            }

            await PointerOn(Find("CaptureIntervalText"));
            await Shot("22-capture-sheet-reason", 1200);
            await MousePress("CaptureUnitSeconds");
            var single = _session.Shell.Capture.Unit;
            await MousePress("CaptureCountPlusButton");
            await MousePress("CaptureUnitSeconds");
            if (single != VideoPlayer.Core.Capture.CaptureIntervalUnit.Frames || _session.Shell.Capture.Unit != VideoPlayer.Core.Capture.CaptureIntervalUnit.Seconds)
            {
                Problems.Add($"a press on 초 gave {single} with one picture, where it is off, and {_session.Shell.Capture.Unit} with two");
            }

            await MousePress("CaptureUnitFrames");
            await Pointer(0.05, 0.5);
            await Shot("22-capture-sheet-2");
            await MousePress("CaptureCancelButton");
            RequireClosed("캡처", _session.Shell.Capture.Open);
        });
        await Step("subtitle sheet", async () =>
        {
            Click("SubtitlesMenu_Click");
            await Shot("23-subtitle-sheet");
            RequireDrawn("SubtitleSheet");
            await PressSubtitle("PrimarySubtitleRows", 0, "주 자막 · 꺼짐, 선택됨");
            await PressSubtitle("PrimarySubtitleRows", 1, "주 자막 · 봄날의 기록 S01E01 첫 만남.srt, 선택됨");
            Key(0x0D);
            await Wait(300);
            if (!SubtitleRows("PrimarySubtitleRows")[0].IsKeyboardFocused)
            {
                Problems.Add($"Enter over the open subtitle sheet went to {KeyboardAt()}, not to its first row");
            }

            await MousePress("SubtitlesCloseButton");
            RequireClosed("자막", _session.Shell.Subtitles.Open);
        });
        await Step("skip seconds sheet", async () =>
        {
            Click("JumpSecondsMenu_Click");
            await Shot("24-jump-sheet");
            // Held down + goes on counting; let go, it gives the keyboard back, so Enter confirms and does not press + again.
            await MousePress("JumpSecondsPlusButton", hold: 900);
            var shown = _session.Shell.Jump.Draft;
            Key(0x0D);
            await Wait(300);
            var kept = _session.JumpSeconds;
            if (shown < 13 || kept != shown)
            {
                Problems.Add($"+ held down for a moment gave {shown} seconds and Enter kept {kept}");
            }

            RequireClosed("이동 간격", _session.Shell.Jump.Open);
            _session.OpenJumpSecondsSheet();
            _session.NudgeJumpSecondsDraft(10 - kept);
            _session.ConfirmJumpSeconds();
            Call("RefreshShell");
        });

        await Step("playlist", async () =>
        {
            Click("ToggleSidebar_Click");
            await Wait(600);
            await PointerOn(Find("SidebarList"), 0.5, 0.14);
            await Shot("30-playlist");
            Click("PlaylistView_Click");
            await Wait(2500);
            var list = (Controls.ListBox)Find("SidebarList");
            await PointerOn(list, 0.5, 0.9);
            await Shot("31-playlist-thumbnails");
            // The long name fills both lines beside its picture: it is not cut in the first one above an empty second.
            var longest = list.Items.OfType<Controls.ListBoxItem>()
                .Select(static row => row.Content is Controls.Grid { Children: [_, Controls.Grid { Children: [Controls.TextBlock name, ..] }] } ? name : null)
                .MaxBy(static name => name?.Text.Length ?? 0);
            var ink = longest is null ? 0 : System.Windows.Media.VisualTreeHelper.GetDrawing(longest)?.Bounds.Bottom ?? 0;
            if (ink < 20)
            {
                Problems.Add($"the name '{longest?.Text}' beside its picture ends {ink:0} px down, so only one of its two lines is drawn");
            }

            Click("PlaylistView_Click");
            // The empty space below the rows is no request to play the chosen one again.
            await PointerOn(list, 0.5, 0.9);
            foreach (var button in new uint[] { 2, 4, 2, 4 })
            {
                Native.mouse_event(button, 0, 0, 0, 0);
            }

            await Wait(600);
            if (!_session.Shell.IsPaused)
            {
                Problems.Add("a double click below the playlist rows started a video");
            }

            Call("RemoveSidebarItem", list.Items.OfType<Controls.ListBoxItem>().Last(static row => row.IsEnabled).Tag);
            await Shot("32-playlist-undo");
            Click("ClearPlaylist_Click");
            await Shot("33-playlist-clear");
            // Closed and opened again, as P does it: the way back is still offered.
            Call("CloseSidebarToStage");
            await Wait(300);
            Call("OpenSidebarWithFocus");
            await Wait(400);
            if (!Find("PlaylistUndoBar").IsVisible)
            {
                Problems.Add("the undo of an emptied playlist is not offered any more after the panel was closed and opened again");
            }

            Call("UndoPlaylistRemoval");
            Click("ToggleSidebar_Click");
        });
        await Step("half off the screen", HalfOffScreen, 60);
        await Step("maximized window", Maximized);

        await Step("notices", async () =>
        {
            Click("Snapshot_Click");
            await Wait(900);
            await Shot("40-banner-snapshot");
            RequireDrawn("CaptureBanner");
            _session.ToggleMute();
            Call("RefreshShell");
            await Shot("41-muted");
            _session.ToggleMute();
        });
        await Step("next episode", async () =>
        {
            Click("LoopPlaybackButton");
            _session.SetSpeed(1);
            await Seek(33);
            Click("PlayButton");
            await Shot("42-next-episode", 900);
            if (!_session.Shell.NextEpisode.ShowCta || Find("NextCtaButton") is not { IsVisible: true })
            {
                Problems.Add($"다음 화 is not offered at {_session.Engine.Position:0.0} of {_session.Engine.Duration:0.0} s (another episode: {_session.Shell.Transport.HasNext})");
            }

            RequireDrawn("NextCtaButton");
            await PointerOn(Find("NextCtaButton"));
            await Shot("42-next-episode-hover");
            Click("PlayButton");
        });
        await Step("bright picture", async () =>
        {
            Open(bright);
            await Wait(2000);
            await Pointer(0.5, 0.5);
            await Shot("43-bright-playing");
            RequireRoundCorners("TransportBar");
            Click("PlayButton");
            _session.SkipForward();
            Call("RefreshShell");
            await Shot("44-bright-paused");
            await PointerOn(Find("VolumeSlider"), 0.5);
            Native.mouse_event(0x800, 0, 0, unchecked((uint)-120), 0);
            await Shot("45-bright-volume");
        });
        var last = _session.Current?.Path;
        await Step("a file that is not there", async () => { Open(Path.Combine(_media, "없는 영상.mp4")); await Shot("46-open-failed"); });
        await Step("an address without yt-dlp", async () => { _session.OpenUrl("https://youtu.be/AAAAAAAAAAA"); await Shot("47-youtube-missing", 1200); });
        await Step("the last video from the start page", async () =>
        {
            Find("EmptyResumeButton").Focus();
            await Shot("47-start-resume");
            var offered = Find("EmptyResumeButton").IsVisible;
            Key(0x0D);
            await Wait(1500);
            Expect(offered && _session.Current?.Path == last, $"the start page offers the last video: {offered}; Enter on it opened '{_session.Current?.Path}'");
        });

        await Step("keyboard only", () => KeyboardOnly(first));
        await Step("keyboard only: playlist", PlaylistByKeyboard);
        await Step("keyboard only: a sheet, a held key and another window", KeyboardComesBack);
        await Step("keyboard only: fullscreen", () => FullscreenByKeyboard(first));
        await Step("a notice behind another window", NoticeBehindAnotherWindow);
        await Step("a tooltip and another window", ToolTipOfAClosedBar);
        await Step("what a screen reader hears", ScreenReader);
        await Step("a low screen", LowScreen);
        await Step("the clock of the window after an error", ClockAfterAnError);
        await Step("a letter in Korean typing mode", LetterInKoreanMode);

        await Step("fullscreen", FullscreenBar, 40);
        await Step("pointer and picture: clicks", PictureClicks);
        await Step("pointer and picture: rest and seek bar", PointerAtRest);
        await Step("upright video", async () =>
        {
            Open(Path.Combine(_media, "기타", "세로 영상.mp4"));
            await Wait(2500);
            await Pointer(0.5, 0.5);
            _session.SetSpeed(1.25);
            Click("PlayButton");
            await Shot("51-upright");
            _session.SetSpeed(1);
            Click("Snapshot_Click");
            await Wait(900);
            Click("LoopPlaybackButton");
            await Shot("51-upright-notices");
            Click("LoopPlaybackButton");
            Click("SubtitlesMenu_Click");
            await Shot("52-upright-subtitles");
            Key(0x1B);
            await Wait(200);
            Click("ClipSaveMenu_Click");
            await Shot("53-upright-clip-sheet");
            Click("ClipCancel_Click");
            Click("CaptureMenu_Click");
            await Shot("54-upright-capture-sheet");
            Click("CaptureCancel_Click");
            Click("QuickMenuButton");
            await Shot("55-upright-quick-menu");
            Key(0x1B);
        });

        await Step("subtitles inside the video", SubtitlesInsideTheVideo);
        await Step("a subtitle file of any name", SubtitleOfAnyName, 40);
        // Two re-encodes beside a playing video: at 150 percent the machine of the tour needed 17 to 46 seconds for it.
        await Step("cancel a clip save", CancelClip, 50);

        await Dialog("60-shortcuts", "ShowShortcuts");
        await Dialog("61-open-url", "OpenUrl_Click");
        await Step("a notice over a running job", NoticeOverJob);
        await Step("a long youtube list", LongYouTubeList);
        await Dialog("62-youtube-list-empty", "YouTubeListSheet_Click");
        _session.AddYouTubeLinks("https://youtu.be/AAAAAAAAAAA https://youtu.be/BBBBBBBBBBB https://youtu.be/CCCCCCCCCCC", null);
        await Dialog("63-youtube-list", "YouTubeListSheet_Click");
        await Step("63-youtube-list-playing", async () =>
        {
            // YouTube cannot play here: the player is told that the second one does.
            var current = typeof(PlaybackSession).GetProperty(nameof(PlaybackSession.Current))!;
            var before = _session.Current;
            current.SetValue(_session, MediaIdentity.FromUrl("https://www.youtube.com/watch?v=BBBBBBBBBBB"));
            try
            {
                await Modal("63-youtube-list-playing", () => Click("YouTubeListSheet_Click"));
            }
            finally
            {
                current.SetValue(_session, before);
            }
        });
        await Step("questions", Questions);
        await Step("right-click menu of a text box", TextBoxMenu);

        await Step("series page", async () =>
        {
            Size(1280, 800);
            Open(first);
            await Wait(1200);
            Call("OpenFolderPage", _media);
            await Shot("70-series", 1200);
            var episodes = (Controls.DataGrid)((Controls.UserControl)Find("SeriesPage")).FindName("SeriesGrid");
            bool OnPlaying() => System.Windows.Input.Keyboard.FocusedElement is System.Windows.DependencyObject focused
                && Controls.ItemsControl.ContainerFromElement(episodes, focused) is Controls.DataGridRow { Item: VideoPlayer.Core.Shell.SeriesListItem { Kind: "episode-current" } };
            var starts = OnPlaying();
            Key(0x09);
            await Wait(200);
            var left = !episodes.IsKeyboardFocusWithin;
            await ShiftTab();
            if (!starts || !left || !OnPlaying())
            {
                Problems.Add($"series page: the keyboard starts on the playing episode: {starts}; one Tab leaves the list: {left}; Shift+Tab comes back to that episode: {OnPlaying()}");
            }

            Size(960, 600);
            await Shot("71-series-small");
            Call("OpenFolderPage", Directory.CreateDirectory(Path.Combine(_media, "빈 폴더")).FullName);
            await Shot("72-series-empty");
            Key(0x1B);
            await Wait(300);
            Expect(!Find("SeriesPage").IsVisible && _window.IsKeyboardFocused, $"Esc on the folder page: still there {Find("SeriesPage").IsVisible}, the keyboard is on {KeyboardAt()}");

            // Without a mouse: back to the folders, down to the next one, into its list, play.
            Call("OpenFolderPage", _media);
            await Wait(600);
            await ShiftTab();
            Key(0x28);
            await Wait(300);
            Key(0x09);
            await Wait(200);
            Key(0x0D);
            await Wait(1200);
            if (Path.GetFileName(Path.GetDirectoryName(_session.Current?.Path)) != "기타")
            {
                Problems.Add($"series page: Shift+Tab, Down, Tab and Enter played '{_session.Current?.Path}'");
            }
        });
        await Step("a long playlist and its keys", LongPlaylist);
    }

    // A notice takes the banner of a running job for a moment only; then the job has to say again what it is doing, with its bar.
    private static async Task NoticeOverJob()
    {
        var job = _window.GetType().GetField("_downloadCts", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var percent = _window.GetType().GetField("_downloadPercent", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var bar = Find("ClipBannerProgress");
        job.SetValue(_window, new CancellationTokenSource());
        Call("ShowJobProgress", YouTubeDownload.ProgressText(null), true);
        await Shot("61-job-section");
        percent.SetValue(_window, 42d);
        var text = YouTubeDownload.ProgressText(42);
        Call("ShowJobProgress", text, true);
        await Shot("61-job");
        var before = bar.IsVisible;
        Click("LoopPlaybackButton");
        await Shot("61-job-notice");
        var during = bar.IsVisible || _session.Shell.ClipBanner.Text == text;
        await Wait(4000);
        await Shot("61-job-after-notice");
        if (!before || during || !bar.IsVisible || _session.Shell.ClipBanner.Text != text)
        {
            Problems.Add($"a notice over a running job: bar before {before}, bar or job text with the notice {during}, then '{_session.Shell.ClipBanner.Text}' with bar {bar.IsVisible}");
        }

        job.SetValue(_window, null);
        percent.SetValue(_window, null);
        Click("LoopPlaybackButton");
        // The longest line this banner gets, beside its button.
        Call("ShowSummaryBanner", VideoPlayer.Core.Clip.ClipBannerKind.Info, VideoPlayer.Core.Summary.SummaryCopy.OllamaOff, _media);
        await Shot("61-summary-without-ai");
        _session.Shell.ClipBanner.Clear();
    }

    // More videos than the submenu has rows, the question of 목록 비우기, and leaving the sheet while it saves texts.
    private static async Task LongYouTubeList()
    {
        string[] names = ["왜? 1/2: \"끝\" | 뒷이야기", "밑줄_있는_제목 <3", string.Concat(Enumerable.Repeat("끝까지 보이지 않는 아주 긴 제목 ", 6))];
        // The submenu shows the last 15, so the special titles come after the first three.
        for (var i = 0; i < 18; i++)
        {
            _session.YouTubeList.Add($"DDDDDDDDD{i:00}", i is >= 3 and < 6 ? names[i - 3] : i == 6 ? null : $"저장한 영상 {i + 1}");
        }

        Call("OpenStageMenuFromKeyboard");
        await Wait(400);
        var menu = ((Controls.Button)Find("QuickMenuButton")).ContextMenu!;
        var youtube = menu.Items.OfType<Controls.MenuItem>().Single(static item => item.Tag is "youtube");
        youtube.IsSubmenuOpen = true;
        await Wait(300);
        youtube.Items.OfType<Controls.MenuItem>().Single(static item => item.Tag is "youtubeSaved").IsSubmenuOpen = true;
        await Shot("61-youtube-saved");
        menu.IsOpen = false;
        await Wait(300);

        var shown = _window.Dispatcher.BeginInvoke(() => Click("YouTubeListSheet_Click"));
        await Wait(700);
        var sheet = System.Windows.Application.Current.Windows.OfType<VideoPlayer.App.YouTubeListSheet>().Single();
        var clear = (Controls.Button)sheet.FindName("ClearButton");
        var says = (Controls.TextBlock)sheet.FindName("StatusText");
        Key(0x10);
        await Wait(100);
        clear.Focus();
        // Enter held down: it asks once, and the repeated key is no answer.
        Native.keybd_event(0x0D, 0, 0, 0);
        await Wait(50);
        Native.keybd_event(0x0D, 0, 0, 0);
        await Wait(50);
        Native.keybd_event(0x0D, 0, 2, 0);
        await Shot("61-youtube-list-clear");
        var question = says.Text;
        ((Controls.TextBox)sheet.FindName("LinkBox")).Focus();
        var takenBack = says.Text.Length == 0;
        Press(clear);
        if (question.Length == 0 || !takenBack || says.Text != question || _session.YouTubeList.Items.Count != 18)
        {
            Problems.Add($"목록 비우기: '{question}', taken back {takenBack}, then '{says.Text}' and {_session.YouTubeList.Items.Count} videos");
        }

        var exporting = sheet.GetType().GetField("_exporting", BindingFlags.Instance | BindingFlags.NonPublic)!;
        exporting.SetValue(sheet, true);
        // Alt+F4 held down is one press, too: it asks and does not answer itself.
        var closeAsked = sheet.GetType().GetField("_closeAsked", BindingFlags.Instance | BindingFlags.NonPublic)!;
        Native.keybd_event(0x12, 0, 0, 0);
        Native.keybd_event(0x73, 0, 0, 0);
        await Wait(200);
        Native.keybd_event(0x73, 0, 0, 0);
        await Wait(200);
        Native.keybd_event(0x73, 0, 2, 0);
        Native.keybd_event(0x12, 0, 2, 0);
        await Wait(100);
        if (!sheet.IsVisible || closeAsked.GetValue(sheet) is not true)
        {
            Problems.Add($"Alt+F4 held down while the sheet saves texts: asked {closeAsked.GetValue(sheet)}, still open {sheet.IsVisible}");
        }

        closeAsked.SetValue(sheet, false);
        Key(0x09);
        await Wait(200);
        Key(0x1B);
        await Shot("61-youtube-list-closing");
        var asked = sheet.IsVisible;
        Key(0x1B);
        await Wait(400);
        if (!asked || sheet.IsVisible)
        {
            Problems.Add($"Esc while the sheet saves texts: asked {asked}, still open after the second one {sheet.IsVisible}");
        }

        CloseDialogs();
        await shown;

        // Over a player in the corner, and higher than the screen (the player says how high it may be), the sheet still ends up on the screen;
        // and a player that closes does not wait for the sheet's question.
        var work = System.Windows.SystemParameters.WorkArea;
        var player = new System.Windows.Window { Left = work.Right - 200, Top = work.Bottom - 100, Width = 200, Height = 100 };
        player.Show();
        var over = new VideoPlayer.App.YouTubeListSheet(_session, null) { Owner = player, Height = 2000, MaxHeight = work.Height };
        over.Show();
        await Wait(300);
        var place = new System.Windows.Rect(over.Left, over.Top, over.ActualWidth, over.ActualHeight);
        work.Inflate(1, 1);
        Press((Controls.Button)over.FindName("ClearButton"));
        Press((Controls.Button)over.FindName("ClearButton"));
        exporting.SetValue(over, true);
        player.Close();
        if (!work.Contains(place) || _session.YouTubeList.Items.Count != 0 || over.IsVisible)
        {
            Problems.Add($"the sheet over a player in the corner: at {place} on {work}, {_session.YouTubeList.Items.Count} videos after two presses, open after the player closed: {over.IsVisible}");
        }

        _window.Activate();
    }

    // Hundreds of episodes: only the rows that are scrolled to are made and get a picture, and the keyboard stays on its row.
    private static async Task LongPlaylist()
    {
        var folder = Directory.CreateDirectory(Path.Combine(_media, "긴 드라마")).FullName;
        var names = Enumerable.Range(1, 300).Select(static number => $"긴 드라마 S01E{number:000} {number}번째 이야기.mp4").ToList();
        var clip = File.ReadAllBytes(Path.Combine(_media, "봄날의 기록 S01E01 첫 만남.mp4"));
        byte[] unplayable = [0];
        for (var i = 0; i < names.Count; i++)
        {
            File.WriteAllBytes(Path.Combine(folder, names[i]), i is 149 or 150 ? clip : unplayable);
        }

        Open(Path.Combine(folder, names[149]));
        await Wait(1200);
        Call("OpenSidebarWithFocus");
        await Shot("35-playlist-long", 900);
        var rows = ((Controls.ListBox)Find("SidebarList")).Items;
        var made = rows.OfType<Controls.ListBoxItem>().Count(static row => System.Windows.Media.VisualTreeHelper.GetParent(row) is not null);

        // Down to the next episode, Alt+Down moves it one place on, Enter plays it.
        var next = names[150];
        Key(0x28);
        await Wait(200);
        // The arrow as a keyboard sends it, an extended key: without the flag it is the 2 of the number pad, and Alt with it types a character code.
        Native.keybd_event(0x12, 0, 0, 0);
        Native.keybd_event(0x28, 0, 1, 0);
        Native.keybd_event(0x28, 0, 3, 0);
        Native.keybd_event(0x12, 0, 2, 0);
        await Wait(500);
        var place = _session.FolderEpisodes.Select(static episode => episode.FileName).ToList().IndexOf(next);
        var moved = FocusedEpisode();
        Key(0x0D);
        await Shot("36-playlist-long-keys", 1500);
        var playing = Path.GetFileName(_session.Current?.Path);
        if (place != 151 || moved != next || playing != next || FocusedEpisode() != next)
        {
            Problems.Add($"keys in the playlist: Alt+Down put it at {place} with the keyboard on '{moved}'; Enter played '{playing}' with the keyboard on '{FocusedEpisode()}'");
        }

        Click("PlaylistView_Click");
        await Shot("37-playlist-long-thumbnails", 2500);
        var asked = rows.OfType<Controls.ListBoxItem>().Count(static row => row.Content is Controls.Grid { Children: [Controls.Border { IsLoaded: true }, ..] });
        if (made is 0 or > 150 || asked is 0 or > 100)
        {
            Problems.Add($"of {rows.Count} playlist rows {made} were made, and {asked} asked for a picture");
        }
    }

    private static Task ShiftTab()
    {
        Native.keybd_event(0x10, 0, 0, 0);
        Key(0x09);
        Native.keybd_event(0x10, 0, 2, 0);
        return Wait(200);
    }

    private static string FocusedEpisode()
        => System.Windows.Input.Keyboard.FocusedElement is Controls.ListBoxItem { Tag: VideoPlayer.Core.Series.SeriesEpisode episode }
            ? episode.FileName
            : $"{System.Windows.Input.Keyboard.FocusedElement?.GetType().Name}";

    // Esc has to stop ffmpeg, remove the unfinished file and say so.
    private static async Task CancelClip()
    {
        var folder = Directory.CreateTempSubdirectory("ieseo-clips-").FullName;
        Open(Path.Combine(_media, "기타", "긴 영상.mp4"));
        await Wait(1500);
        await Seek(1);
        Click("RangeStart_Click");
        await Seek(_session.Engine.Duration - 2);
        Click("RangeEnd_Click");
        // Away from the end: there 다음 화 opens another video, and that closes the sheet.
        await Seek(1);
        _session.SetClipFolder(folder);
        Click("ClipSaveMenu_Click");
        _session.SetClipFormat(VideoPlayer.Core.Clip.ClipFormat.Exact);
        Call("RefreshShell");
        Click("ClipSave_Click");
        await Shot("56-clip-saving", 1200);
        var running = _session.Shell.ClipBanner.Text;
        var writing = Directory.GetFiles(folder).Length;
        Key(0x1B);
        await Wait(1500);
        await Shot("57-clip-cancelled");
        var after = _session.Shell.ClipBanner.Text;
        if (writing != 1 || !running.Contains("Esc", StringComparison.Ordinal) || Directory.GetFiles(folder).Length != 0 || !after.Contains("취소", StringComparison.Ordinal))
        {
            Problems.Add($"Esc did not cancel the clip save: '{running}', {writing} file while saving; '{after}', {Directory.GetFiles(folder).Length} left");
        }

        // 취소 in the sheet stops the save as well, and closes the sheet only when nothing runs.
        await MousePress("ClipSaveButton");
        await Wait(1200);
        writing = Directory.GetFiles(folder).Length;
        await MousePress("ClipCancelButton");
        await Wait(1200);
        after = _session.Shell.ClipBanner.Text;
        if (writing != 1 || !_session.Shell.Clip.Open || Directory.GetFiles(folder).Length != 0 || !after.Contains("취소", StringComparison.Ordinal))
        {
            Problems.Add($"취소 did not cancel the clip save: {writing} file while saving; '{after}', {Directory.GetFiles(folder).Length} left, sheet open {_session.Shell.Clip.Open}");
        }

        await MousePress("ClipCancelButton");
        RequireClosed("구간 저장", _session.Shell.Clip.Open);
    }

    // The ✕ must be whole on the screen, the playlist must leave the title bar free, and fullscreen must give the window back as it was.
    private static async Task Maximized()
    {
        _window.WindowState = System.Windows.WindowState.Maximized;
        await Wait(700);
        Click("ToggleSidebar_Click");
        await Pointer(0.3, 0.01);
        await Shot("34-playlist-maximized", 700);
        await BesideThePlaylist();
        var screen = System.Windows.Forms.Screen.PrimaryScreen!.WorkingArea;
        var close = OnScreen("CloseWindowButton");
        if (close.Right > screen.Right + 0.5 || close.Top < screen.Top - 0.5)
        {
            Problems.Add($"the close button of the maximized window is at {close}, the screen ends at {screen.Right}");
        }

        var panel = OnScreen("SidebarPanel");
        if (panel.IntersectsWith(close) || panel.IntersectsWith(OnScreen("SeekSlider")) || panel.Right > screen.Right + 0.5)
        {
            Problems.Add($"the playlist at {panel} covers the title bar or the seek bar, or leaves the screen");
        }

        Click("ToggleSidebar_Click");
        Click("Fullscreen_Click");
        await Wait(700);
        Click("Fullscreen_Click");
        await Wait(700);
        await Pointer(0.3, 0.01);
        await Shot("35-maximized-after-fullscreen");
        if (_window.WindowState != System.Windows.WindowState.Maximized || OnScreen("CloseWindowButton").Right > screen.Right + 0.5)
        {
            Problems.Add($"after fullscreen the window is {_window.WindowState}, not maximized as before");
        }

        // Pulled down by its title bar the window comes loose.
        Native.mouse_event(2, 0, 0, 0, 0);
        for (var y = 0.03; y < 0.3; y += 0.03)
        {
            Native.SetCursorPos((int)(screen.Width * 0.3), (int)(screen.Height * y));
            await Wait(40);
        }

        Native.mouse_event(4, 0, 0, 0, 0);
        await Shot("36-pulled-loose", 700);
        if (_window.WindowState != System.Windows.WindowState.Normal)
        {
            Problems.Add("a maximized window does not come loose when its title bar is pulled down");
        }

        _window.WindowState = System.Windows.WindowState.Normal;
        Size(1280, 800);
        await Wait(500);
    }

    // The playlist lies over the picture here. It hid the countdown with its 취소 and the sheets that hang on the right.
    private static async Task BesideThePlaylist()
    {
        var list = OnScreen("SidebarPanel");
        foreach (var (sheet, open, closed) in new[]
                 {
                     ("CaptureSheet", "CaptureMenu_Click", "CaptureCancel_Click"), ("SubtitleSheet", "SubtitlesMenu_Click", "SubtitlesClose_Click"), ("JumpSecondsSheet", "JumpSecondsMenu_Click", "JumpSecondsCancel_Click")
                 })
        {
            Click(open);
            await Wait(500);
            var at = OnScreen(sheet);
            Expect(Find(sheet).IsVisible && !at.IntersectsWith(list), $"{sheet} at {at} (visible {Find(sheet).IsVisible}) lies under the playlist at {list}");
            if (sheet == "CaptureSheet")
            {
                await Shot("34-sheet-beside-playlist", 100);
            }

            Click(closed);
            await Wait(200);
        }

        _session.Shell.CaptureBanner.Show(VideoPlayer.Core.Capture.CaptureBannerKind.Failure, $"{UiCopy.CaptureSaveFailed} {UiCopy.CaptureSaveFailed}");
        _session.Shell.CaptureBanner.FolderPath = _media;
        Call("RefreshShell");
        await Wait(400);
        var notice = OnScreen("CaptureBanner");
        var line = (Controls.TextBlock)Find("CaptureBannerText");
        var lines = line.Text.Split('\n').Length;
        // A line of 13 px is about 17 px high. More would mean that Windows broke a line of its own, and that is inside a word.
        Expect(!notice.IntersectsWith(list) && lines > 1 && line.ActualHeight / lines < 22,
            $"a long notice at {notice} beside the playlist at {list}: {lines} lines are {line.ActualHeight:0} px high");
        await Shot("34-notice-beside-playlist", 100);
        _session.DismissCaptureBanner();
        Call("RefreshShell");
    }

    // The player asks in its own window. Saying no must change nothing, and Enter alone must not start the large download.
    private static async Task Questions()
    {
        Click("CaptureMenu_Click");
        _session.NudgeCaptureCount(60);
        Call("RefreshShell");
        var question = _window.Dispatcher.BeginInvoke(() => Click("CaptureStart_Click"));
        await Shot("64-question-capture", 900);
        CloseDialogs();
        await question;
        if (!_session.Shell.Capture.Open)
        {
            Problems.Add("the capture went on without a yes");
        }

        _session.NudgeCaptureCount(-60);
        Click("CaptureCancel_Click");

        bool? answer = null;
        var asked = _window.Dispatcher.BeginInvoke(() => answer = VideoPlayer.App.ConfirmDialog.Ask(
            _window, SummaryCopy.ModelDownloadQuestion(WhisperModel.Name, WhisperModel.Bytes), SummaryCopy.ModelDownloadYes, careful: true));
        await Shot("65-question-download", 900);
        Key(0x0D);
        await asked;
        if (answer != false)
        {
            Problems.Add("Enter alone said yes to the download");
        }

        foreach (var (name, why) in new[] { ("65-question-no-ai", SummaryCopy.OllamaOff), ("65-question-no-model", SummaryCopy.OllamaNoModel) })
        {
            await Modal(name, () => VideoPlayer.App.ConfirmDialog.Ask(_window, SummaryCopy.WithoutModelQuestion(why), SummaryCopy.WithoutModelYes, careful: true));
        }
    }

    private static async Task TextBoxMenu()
    {
        var shown = _window.Dispatcher.BeginInvoke(() => Click("OpenUrl_Click"));
        await Wait(700);
        var box = (Controls.TextBox)System.Windows.Application.Current.Windows.OfType<VideoPlayer.App.OpenUrlDialog>().Single().FindName("UrlBox");
        box.Text = "https://example.com/video.mp4";
        await PointerOn(box, 0.2);
        Native.mouse_event(8, 0, 0, 0, 0);
        Native.mouse_event(16, 0, 0, 0, 0);
        await Shot("66-text-box-menu", 700);
        if (box.ContextMenu is not { IsOpen: true } menu || !menu.Items.OfType<Controls.MenuItem>().Last().IsEnabled)
        {
            Problems.Add("the right-click menu of the link box did not open, or cannot select the text");
        }

        CloseDialogs();
        await shown;
    }

    private static async Task Step(string name, Func<Task> body, int seconds = 25)
    {
        Console.WriteLine($"{Clock.Elapsed.TotalSeconds,6:0.0}s {name}");
        try
        {
            var run = body();
            if (await Task.WhenAny(run, Wait(seconds * 1000)) != run)
            {
                Problems.Add($"{name}: did not finish in {seconds} seconds");
                CloseDialogs();
                Key(0x1B);
                return;
            }

            await run;
        }
        catch (Exception ex)
        {
            Problems.Add($"{name}: {(ex as TargetInvocationException)?.InnerException ?? ex}");
        }

        await Wait(250);
    }

    // ShowDialog pumps its own loop; the picture is taken from inside it.
    private static async Task Modal(string name, Action open, int settle = 900)
    {
        var shown = _window.Dispatcher.BeginInvoke(open);
        await Shot(name, settle);
        CloseDialogs();
        Key(0x1B);
        await shown;
    }

    private static Task Dialog(string name, string handler) => Step(name, () => Modal(name, () => Click(handler)));

    private static void CloseDialogs()
    {
        foreach (var dialog in System.Windows.Application.Current.Windows.OfType<System.Windows.Window>().Where(static window => window != _window && window.IsVisible).ToList())
        {
            dialog.Close();
        }
    }

    // A track inside the video shows without anyone choosing it: it has the tick, not 꺼짐. A list too long for the smallest window scrolls.
    private static async Task SubtitlesInsideTheVideo()
    {
        var video = Path.Combine(_media, "기타", "봄날의 기록 특별편 비 오는 정류장에서 다시 만난 두 사람의 아주 긴 하루.mkv");
        Open(video);
        await Wait(1500);
        Click("PlayButton");
        Size(1280, 800);
        Click("SubtitlesMenu_Click");
        await Shot("23-subtitle-sheet-embedded");
        RequireChosen("PrimarySubtitleRows", "주 자막 · 내장 1: 한국어 · 본편, 선택됨");
        RequireChosen("SecondarySubtitleRows", "보조 자막 · 꺼짐, 선택됨");
        await PressSubtitle("PrimarySubtitleRows", 2, "주 자막 · 내장 2: 영어, 선택됨");
        await PressSubtitle("SecondarySubtitleRows", 1, "보조 자막 · 내장 1: 한국어 · 본편, 선택됨");
        Key(0x1B);
        await Wait(300);

        var files = new[] { "ko", "en", "ja", "fr" }.Select(language => Path.ChangeExtension(video, language + ".srt")).ToList();
        files.ForEach(static file => File.WriteAllText(file, "1\n00:00:01,000 --> 00:00:30,000\n자막\n"));
        Size(960, 600);
        await Wait(300);
        Click("SubtitlesMenu_Click");
        await Shot("23-subtitle-sheet-long");
        var sheet = Find("SubtitleSheet");
        var end = sheet.PointToScreen(new System.Windows.Point(0, sheet.ActualHeight)).Y;
        var controller = Find("TransportBar").PointToScreen(new System.Windows.Point(0, 0)).Y;
        if (SubtitleRows("PrimarySubtitleRows").Count != 7 || end > controller)
        {
            Problems.Add($"{SubtitleRows("PrimarySubtitleRows").Count} rows in a sheet that ends at {end:0}, the controller begins at {controller:0}");
        }

        Key(0x1B);
        files.ForEach(File.Delete);
        Size(1280, 800);
        await Wait(300);
    }

    private static List<Controls.Button> SubtitleRows(string list) => ((Controls.Panel)Find(list)).Children.OfType<Controls.Button>().ToList();

    private static async Task PressSubtitle(string list, int row, string says)
    {
        await MousePress(SubtitleRows(list)[row]);
        RequireChosen(list, says);
    }

    private static void RequireChosen(string list, string says)
    {
        var chosen = string.Join(" + ", SubtitleRows(list).Select(System.Windows.Automation.AutomationProperties.GetName).Where(static name => name.EndsWith("선택됨", StringComparison.Ordinal)));
        if (chosen != says)
        {
            Problems.Add($"{list} has the tick on '{chosen}', not on '{says}'");
        }
    }

    private static void RequireClosed(string sheet, bool open)
    {
        if (open)
        {
            Problems.Add($"the sheet {sheet} did not close");
        }
    }

    private static string KeyboardAt() => System.Windows.Input.Keyboard.FocusedElement is System.Windows.FrameworkElement element ? $"{element.GetType().Name} {element.Name}" : "nothing";

    private static Task MousePress(string name, int hold = 60) => MousePress(Find(name), hold);

    // With the real mouse. Click raises the event by itself and so cannot see that something swallows the press on its way to the button.
    private static async Task MousePress(System.Windows.FrameworkElement element, int hold = 60)
    {
        await PointerOn(element);
        Native.mouse_event(2, 0, 0, 0, 0);
        await Wait(hold);
        Native.mouse_event(4, 0, 0, 0, 0);
        await Wait(300);
    }

    private static void Open(string path) => Call("OpenPaths", (IEnumerable<string>)[path]);

    // On an enlarged screen the window gets what fits, as it would by hand.
    private static void Size(double width, double height)
    {
        var work = System.Windows.SystemParameters.WorkArea;
        _window.Width = Math.Min(width, work.Width);
        _window.Height = Math.Min(height, work.Height);
        _window.Left = Math.Max(work.Left, Math.Min(40, work.Right - _window.Width));
        _window.Top = Math.Max(work.Top, Math.Min(20, work.Bottom - _window.Height));
    }

    private static System.Windows.FrameworkElement Find(string name)
        => _window.FindName(name) as System.Windows.FrameworkElement ?? throw new MissingMemberException(name);

    private static System.Windows.Rect OnScreen(string name)
    {
        var element = Find(name);
        return new System.Windows.Rect(element.PointToScreen(default), element.PointToScreen(new System.Windows.Point(element.ActualWidth, element.ActualHeight)));
    }

    // A button of the window by name, or a handler of the window by name.
    private static void Click(string name)
    {
        if (name.Contains('_', StringComparison.Ordinal) || _window.FindName(name) is not Controls.Primitives.ButtonBase button)
        {
            Call(name, _window, new System.Windows.RoutedEventArgs(Controls.Primitives.ButtonBase.ClickEvent, _window));
            return;
        }

        Press(button);
    }

    // The line of a divider starts where the names of its own menu start, whether or not a row there has a check mark.
    private static void CheckDividers(Controls.ItemsControl menu, string name)
    {
        static double Left(Controls.Control row, string part)
            => ((System.Windows.FrameworkElement)row.Template.FindName(part, row)).PointToScreen(new System.Windows.Point()).X;

        var names = Left(menu.Items.OfType<Controls.MenuItem>().First(static row => row.IsVisible), "Label");
        foreach (var divider in menu.Items.OfType<Controls.Separator>().Where(static line => line.IsVisible))
        {
            if (Math.Abs(Left(divider, "Line") - names) > 1)
            {
                Problems.Add($"a divider in {name} starts at {Left(divider, "Line")}, the names at {names}");
            }
        }
    }

    private static Controls.Button QuickButton(string name)
        => (Controls.Button)((Controls.UserControl)Find("QuickMenuPanelControl")).FindName(name);

    private static void Press(Controls.Primitives.ButtonBase button)
        => button.RaiseEvent(new System.Windows.RoutedEventArgs(Controls.Primitives.ButtonBase.ClickEvent, button));

    private static void Call(string method, params object[] arguments)
    {
        var found = _window.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            .FirstOrDefault(candidate => candidate.Name == method)
            ?? throw new MissingMethodException(method);
        found.Invoke(_window, arguments[..found.GetParameters().Length]);
    }

    private static Task Wait(int milliseconds) => Task.Delay(milliseconds);

    // The engine answers a seek a moment later; a mark set before that would still be the old place.
    private static Task Seek(double seconds)
    {
        _session.SeekAbsolute(seconds);
        return Wait(700);
    }

    private static Task Pointer(double x, double y) => PointerOn(_window, x, y);

    private static async Task PointerOn(System.Windows.FrameworkElement element, double x = 0.5, double y = 0.5)
    {
        var at = element.PointToScreen(new System.Windows.Point(element.ActualWidth * x, element.ActualHeight * y));
        Native.SetCursorPos((int)at.X - 3, (int)at.Y);
        await Wait(60);
        Native.SetCursorPos((int)at.X, (int)at.Y);
        await Wait(400);
    }

    private static void Key(byte code)
    {
        Native.keybd_event(code, 0, 0, 0);
        Native.keybd_event(code, 0, 2, 0);
    }

    private static async Task Front()
    {
        var handle = new System.Windows.Interop.WindowInteropHelper(_window).Handle;
        // Windows lets a process take the foreground only right after input; a tapped Alt counts.
        Native.keybd_event(0x12, 0, 0, 0);
        Native.SetForegroundWindow(handle);
        Native.keybd_event(0x12, 0, 2, 0);
        _window.Activate();
        Size(1280, 800);
        await Wait(1200);
        var scale = System.Windows.Media.VisualTreeHelper.GetDpi(_window).DpiScaleX * 100;
        Console.WriteLine($"active={_window.IsActive} screen={System.Windows.SystemParameters.PrimaryScreenWidth:0}x{System.Windows.SystemParameters.PrimaryScreenHeight:0} scale={scale:0}% render tier={System.Windows.Media.RenderCapability.Tier >> 16} work area={System.Windows.SystemParameters.WorkArea}");
        if (Environment.GetEnvironmentVariable("IESEO_SHOTS_SCALE") is { Length: > 0 } wanted && wanted != scale.ToString("0"))
        {
            Problems.Add($"the screen is at {scale:0}%, not at the {wanted}% asked for");
        }

        if (!_window.IsActive)
        {
            Problems.Add("the window did not become active, so the panels over the picture are missing");
        }
    }

    // One click plays or pauses, two are fullscreen and nothing else. A press that closes a menu, brings the window to the front or drags it is no click.
    private static async Task PictureClicks()
    {
        Open(Path.Combine(_media, "기타", "긴 영상.mp4"));
        await Wait(1500);
        await Pointer(0.5, 0.45);
        Expect(!_session.Shell.IsPaused, "the long video does not play");
        await ClickHere();
        Expect(_session.Shell.IsPaused, "a click on the picture did not pause");
        await ClickHere();
        Expect(!_session.Shell.IsPaused, "a click on the paused picture did not play");

        await ClickHere(2);
        Expect(!_session.Shell.SidebarAvailable && !_session.Shell.IsPaused, $"a double click: fullscreen {!_session.Shell.SidebarAvailable}, paused {_session.Shell.IsPaused}");
        await ClickHere(2);
        Expect(_session.Shell.SidebarAvailable && !_session.Shell.IsPaused, $"a double click in fullscreen: window {_session.Shell.SidebarAvailable}, paused {_session.Shell.IsPaused}");

        await Pointer(0.5, 0.45);
        Native.mouse_event(8, 0, 0, 0, 0);
        Native.mouse_event(16, 0, 0, 0, 0);
        await Wait(700);
        var menu = ((Controls.Button)Find("QuickMenuButton")).ContextMenu!;
        Expect(menu.IsOpen, "a right click on the picture opened no menu");
        await Pointer(0.3, 0.4);
        await ClickHere();
        Expect(!menu.IsOpen && !_session.Shell.IsPaused, $"a click beside the menu: menu open {menu.IsOpen}, paused {_session.Shell.IsPaused}");

        var other = new System.Windows.Window { Width = 200, Height = 120, Left = System.Windows.SystemParameters.PrimaryScreenWidth - 220, Top = 0, ShowInTaskbar = false };
        other.Show();
        await Wait(600);
        Expect(!_window.IsActive, "the second window did not come to the front");
        await ClickHere();
        Expect(_window.IsActive && !_session.Shell.IsPaused, $"a click that brings the window to the front: active {_window.IsActive}, paused {_session.Shell.IsPaused}");
        other.Close();

        var left = _window.Left;
        var at = System.Windows.Forms.Cursor.Position;
        Native.mouse_event(2, 0, 0, 0, 0);
        foreach (var x in new[] { 10, 30, 50 })
        {
            await Wait(80);
            Native.SetCursorPos(at.X + x, at.Y);
        }

        Native.mouse_event(4, 0, 0, 0, 0);
        await Wait(System.Windows.Forms.SystemInformation.DoubleClickTime + 400);
        Expect(_window.Left > left + 10 && !_session.Shell.IsPaused, $"a drag of the picture: moved {_window.Left - left:0}, paused {_session.Shell.IsPaused}");
        _window.Left = left;
    }

    // The pointer leaves a playing picture after three idle seconds and is back with the first move. The seek bar says the time under a
    // pointer that came with two moves and rests, in a video without chapters too, and a key on a focused gauge goes one step of its own.
    private static async Task PointerAtRest()
    {
        await Pointer(0.5, 0.45);
        var shown = SystemPointer();
        await Wait(3700);
        var hidden = (bool)Field("_pointerHidden")!;
        var away = SystemPointer();
        var at = System.Windows.Forms.Cursor.Position;
        Native.SetCursorPos(at.X + 4, at.Y);
        await Wait(150);
        var back = !(bool)Field("_pointerHidden")!;
        Console.WriteLine($"         pointer over the picture: system says {shown}, after the rest {away}, after a move {SystemPointer()}");
        Expect(hidden && back, $"the pointer over a playing picture: hidden after 3 seconds {hidden}, back with a move {back}");

        await Pointer(0.5, 0.5);
        var bar = Find("SeekSlider");
        await PointerOn(bar, 0.4);
        await Shot("48-seek-hint-plain");
        var length = _session.Shell.Transport.Duration;
        Expect(HintIs(0.4 * length), $"the seek bar says '{Hint()}' under a resting pointer, at 40% of {length:0} s");
        if (Field("_seekHint") is Controls.ToolTip { IsOpen: true } hint)
        {
            var middle = hint.PointToScreen(new System.Windows.Point(hint.ActualWidth / 2, 0)).X;
            var pointer = System.Windows.Forms.Cursor.Position.X;
            Expect(Math.Abs(middle - pointer) < 3, $"the time over the seek bar is centred on {middle:0}, the pointer is at {pointer}");
        }

        Native.mouse_event(2, 0, 0, 0, 0);
        await PointerOn(bar, 0.7);
        await Shot("49-seek-drag-plain");
        var reads = ((Controls.TextBlock)Find("OverlayTime")).Text;
        Expect(HintIs(0.7 * length) && reads.StartsWith(Hint() + " / ", StringComparison.Ordinal), $"dragging to 70% of {length:0} s says '{Hint()}' over the bar and '{reads}' on it");
        Native.mouse_event(4, 0, 0, 0, 0);
        await Wait(900);

        bar.Focus();
        var from = _session.Engine.Position;
        Key(0x27);
        await Wait(700);
        var went = _session.Engine.Position - from;
        Expect(Math.Abs(went - _session.JumpSeconds - 0.7) < 2, $"→ on the seek bar went {went:0.0} s, one step is {_session.JumpSeconds} s");

        var volume = Find("VolumeSlider");
        _session.SetVolume(0.5);
        Call("RefreshShell");
        volume.Focus();
        Key(0x26);
        await Wait(200);
        var says = ((Controls.TextBlock)Find("OverlaySkip")).Text;
        Expect(Math.Abs(_session.Engine.Volume - 0.55) < 0.006 && says.EndsWith("55", StringComparison.Ordinal), $"↑ on the volume at 50: {_session.Engine.Volume * 100:0}, the picture says '{says}'");
        // It fills the button row, 28 px. At 150% the bar's two hairlines round up from 1.5 to 2 pixels and take one of the row's 42.
        Expect(volume.ActualHeight > 27, $"the volume gauge can be hit on {volume.ActualHeight:0.0} px only");
        _session.SetVolume(1);
        Call("FocusStage");
    }

    private static async Task ClickHere(int times = 1)
    {
        for (var i = 0; i < times; i++)
        {
            Native.mouse_event(2, 0, 0, 0, 0);
            Native.mouse_event(4, 0, 0, 0, 0);
            await Wait(80);
        }

        await Wait(System.Windows.Forms.SystemInformation.DoubleClickTime + 400);
    }

    private static void Expect(bool holds, string otherwise)
    {
        if (!holds)
        {
            Problems.Add(otherwise);
        }
    }

    private static object? Field(string name)
        => (_window.GetType().GetField(name, BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic) ?? throw new MissingFieldException(name)).GetValue(_window);

    private static string Hint() => Field("_seekHint") is Controls.ToolTip { IsOpen: true } hint ? hint.Content as string ?? "" : "";

    private static bool HintIs(double seconds) => TimeSpan.TryParse(Hint(), out var says) && Math.Abs(says.TotalSeconds - seconds) < 10;

    private static string SystemPointer()
    {
        var info = new Native.CursorInfo { Size = Marshal.SizeOf<Native.CursorInfo>() };
        return !Native.GetCursorInfo(ref info) ? "nothing" : info.Flags switch { 0 => "hidden", 1 => "showing", _ => "suppressed" };
    }

    // Glass that Windows does not round stands in a dark square: outside the rounded corner the picture has to show as it does beside the panel.
    private static void RequireRoundCorners(string name)
    {
        var at = Find(name).PointToScreen(new System.Windows.Point(0, 0));
        using var picture = new System.Drawing.Bitmap(4, 4);
        using (var graphics = System.Drawing.Graphics.FromImage(picture))
        {
            graphics.CopyFromScreen((int)at.X - 3, (int)at.Y - 3, 0, 0, picture.Size);
        }

        var beside = picture.GetPixel(0, 0).GetBrightness();
        var corner = picture.GetPixel(3, 3).GetBrightness();
        Expect(Math.Abs(beside - corner) < 0.15, $"the corner of {name} is not cut away: brightness {corner:0.00}, beside it {beside:0.00}");
    }

    // Everything this process shows: the window, its popups, menus and dialogs.
    private static async Task Shot(string name, int settle = 500)
    {
        await Wait(settle);
        var left = int.MaxValue;
        var top = int.MaxValue;
        var right = int.MinValue;
        var bottom = int.MinValue;
        var self = (uint)Environment.ProcessId;
        Native.EnumWindows((handle, _) =>
        {
            var title = new StringBuilder(64);
            Native.GetClassNameW(handle, title, 64);
            if (Native.GetWindowThreadProcessId(handle, out var owner) != 0 && owner == self && Native.IsWindowVisible(handle)
                && (title.ToString().StartsWith("HwndWrapper", StringComparison.Ordinal) || title.ToString() == "#32770")
                && Native.GetWindowRect(handle, out var rect) && rect.Right > rect.Left && rect.Bottom > rect.Top)
            {
                left = Math.Min(left, rect.Left);
                top = Math.Min(top, rect.Top);
                right = Math.Max(right, rect.Right);
                bottom = Math.Max(bottom, rect.Bottom);
            }

            return true;
        }, 0);
        var screen = System.Windows.Forms.SystemInformation.VirtualScreen;
        left = Math.Max(left - 8, screen.Left);
        top = Math.Max(top - 8, screen.Top);
        right = Math.Min(right + 8, screen.Right);
        bottom = Math.Min(bottom + 8, screen.Bottom);
        if (right <= left || bottom <= top)
        {
            Problems.Add(name + ": nothing is on the screen");
            return;
        }

        using var picture = new System.Drawing.Bitmap(right - left, bottom - top);
        using (var graphics = System.Drawing.Graphics.FromImage(picture))
        {
            graphics.CopyFromScreen(left, top, 0, 0, picture.Size);
        }

        picture.Save(Path.Combine(_out, name + ".png"), System.Drawing.Imaging.ImageFormat.Png);
        ReportCutPopups(name);
    }

    // The panels are nearly black and the sample videos are not: a panel that is open but was never painted lets the picture through.
    // The floating controller is glass, so the picture shows in it, dimmed: at most about two thirds as bright as the bare picture.
    private static void RequireDrawn(string name)
    {
        var element = Find(name);
        if (!element.IsVisible)
        {
            Problems.Add(name + " is not showing");
            return;
        }

        var at = element.PointToScreen(new System.Windows.Point(0, 0));
        var end = element.PointToScreen(new System.Windows.Point(element.ActualWidth, element.ActualHeight));
        using var picture = new System.Drawing.Bitmap((int)(end.X - at.X), (int)(end.Y - at.Y));
        using (var graphics = System.Drawing.Graphics.FromImage(picture))
        {
            graphics.CopyFromScreen((int)at.X, (int)at.Y, 0, 0, picture.Size);
        }

        var limit = name == "TransportBar" ? 180 : 60;
        var dark = 0;
        var all = 0;
        for (var y = 2; y < picture.Height; y += 4)
        {
            for (var x = 2; x < picture.Width; x += 4)
            {
                var pixel = picture.GetPixel(x, y);
                all++;
                dark += Math.Max(pixel.R, Math.Max(pixel.G, pixel.B)) < limit ? 1 : 0;
            }
        }

        if (dark < all * 0.6)
        {
            Problems.Add($"{name} is open and not drawn: {dark} of {all} points are panel, at {at.X:0},{at.Y:0} {picture.Width}x{picture.Height}");
        }
    }

    // A popup window that stayed smaller than its content shows only a part of it.
    private static void ReportCutPopups(string name)
    {
        foreach (var popup in _window.GetType().GetFields(BindingFlags.Instance | BindingFlags.NonPublic)
                     .Select(static field => field.GetValue(_window)).Select(static value => value switch
                     {
                         Controls.Primitives.Popup { IsOpen: true } popup => (popup.Name, popup.Child),
                         App.VideoPanel { IsOpen: true } panel => (panel.Name, panel.Child),
                         _ => (Name: "", Child: (System.Windows.UIElement?)null),
                     }))
        {
            if (popup.Child is not System.Windows.FrameworkElement child
                || System.Windows.PresentationSource.FromVisual(child) is not System.Windows.Interop.HwndSource source
                || !Native.GetWindowRect(source.Handle, out var rect))
            {
                continue;
            }

            Console.WriteLine($"         {name}: {popup.Name} {rect.Left},{rect.Top} {rect.Right - rect.Left}x{rect.Bottom - rect.Top}");
            var scale = source.CompositionTarget?.TransformToDevice.M11 ?? 1;
            var needs = new System.Windows.Size(child.DesiredSize.Width * scale, child.DesiredSize.Height * scale);
            var cut = rect.Right - rect.Left < needs.Width - 1.5 || rect.Bottom - rect.Top < needs.Height - 1.5;
            if (cut)
            {
                Problems.Add($"{name}: {popup.Name} is {rect.Right - rect.Left}x{rect.Bottom - rect.Top} but holds {needs.Width:0}x{needs.Height:0}");
            }
        }
    }

    private static class Native
    {
        public delegate bool WindowVisitor(nint handle, nint state);

        [StructLayout(LayoutKind.Sequential)]
        public struct Rect
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct CursorInfo
        {
            public int Size;
            public int Flags;
            public nint Cursor;
            public int X;
            public int Y;
        }

        [DllImport("user32.dll")]
        public static extern bool GetCursorInfo(ref CursorInfo info);

        [DllImport("user32.dll")]
        public static extern bool EnumWindows(WindowVisitor visitor, nint state);

        [DllImport("user32.dll")]
        public static extern uint GetWindowThreadProcessId(nint handle, out uint process);

        [DllImport("user32.dll")]
        public static extern bool IsWindowVisible(nint handle);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern int GetClassNameW(nint handle, StringBuilder text, int size);

        [DllImport("user32.dll")]
        public static extern bool GetWindowRect(nint handle, out Rect rect);

        [DllImport("user32.dll")]
        public static extern bool SetForegroundWindow(nint handle);

        [DllImport("user32.dll")]
        public static extern bool SetCursorPos(int x, int y);

        [DllImport("user32.dll")]
        public static extern void mouse_event(uint flags, uint x, uint y, uint data, nuint extra);

        [DllImport("user32.dll")]
        public static extern void keybd_event(byte key, byte scan, uint flags, nuint extra);
    }
}
