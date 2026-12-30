# Auto-dev roadmap

State card for the auto-dev loop. Read this first after a context reset.
States: `proposed · approved · in progress · merged · dropped`.
`repository_mode: protected`: merging to `stable` needs the user's explicit instruction; `merge_deploys: yes` means a visible change is shown before it merges.
Verification: `dotnet build src/VideoPlayer.App/VideoPlayer.App.csproj -c Release`, `dotnet test tests/VideoPlayer.Tests/VideoPlayer.Tests.csproj`, `dotnet run --project tests/VideoPlayer.Smoke -c Release`, and the runtime evaluation harness described under *How the 90-point bar is measured*.

## Run 2 — product quality to 90 (started by the user 2026-12-15)

User request: every product function works; five virtual users each score at least 90 in a real run (no false reports); UI design with consistency, unity, visibility, operability and usability. The user also said "decide as recommended" for open product choices; each such choice is marked **Decision** below, so it can be reviewed and reversed.
Branch: `linjingzhu/qa-ux-90`, from `stable` at `644465a`.

### How the 90-point bar is measured

- Evaluators are AI agents playing five personas (P1 drama binge viewer, P2 68-year-old novice, P3 YouTube-list language learner, P4 video editor, P5 low-vision keyboard and screen-reader user). They are not people; a score is the result of this simulated evaluation and says so wherever it is quoted.
- Each evaluator runs the real `Ieseo.exe` (libmpv, ffmpeg, yt-dlp, real YouTube) through a UI-automation harness, captures the window with `PrintWindow`, looks at the pictures, and scores a fixed 100-point rubric: function 30, visibility 15, operability 15, consistency 15, usability and recovery 15, would-keep-using 10. Unobserved items get no score and are listed.
- The Windows session on this machine is locked: real mouse, hover, wheel and drag-and-drop cannot be exercised, and posted mouse messages did not reach WPF. Those stay `NOT VERIFIED` in every score.
- Round 1 (baseline) is the evidence for this roadmap. A final round with new evaluators decides pass or fail. No evaluator sees another's scores or this roadmap.
- Harness and rubric live outside the repository (`%TEMP%\ieseo-qa`) and are copied into `.ai/reports/qa-harness/` when the run ends.

### Baseline (round 1, build `644465a` plus the instance-lock fix)

| Persona | Score | Notes |
| --- | --- | --- |
| P1 김민준 | 61 | A17 B11 C10 D9 E9 F5 (rerun; the first attempt was blocked by a stray app instance) |
| P2 박순자 | 64 | A22 B10 C11 D9 E7 F5 |
| P3 이서연 | 66 | A19 B10 C9 D8 E7 F6 (rerun) |
| P4 최도윤 | 63 | A20 B10 C9 D9 E10 F5 |
| P5 정하늘 | 59 | A21 B8 C8 D9 E9 F4 |


### Challenge result (adversarial-reviewer, selection only, 2026-12-15)

Applied: Q-1 fix location (the real engine's pause flag is never synced at end of file, so a fake-engine test alone passes while the app stays broken); Q-3 split (the sheet already warns about keyframes; the wrong part is the 10 s label, and exact cut is a new format, not a toggle); Q-7 split and a README edit; Q-8 split; Q-2 acceptance made feasible; Q-6 names inner slider parts; Q-10 deferred; Q-11's duplicate-entry claim dropped (two sidebar shots show one entry); Q-13 merged into Q-4; quit confirmation decided. P4's report was refused as a file by its sandbox, so P4 findings are quoted in this file; they are marked "(P4, quoted)".

### Items

Q-0 · Test isolation and second launch (DONE on branch)
- Outcome: a test run never touches the user's saved data, and launching the player twice never writes a crash entry.
- Evidence: P1, P2, P3, P5 recorded `Mutex.ReleaseMutex … App.OnExit` in `crash.log`; code: `OnExit` released a mutex the second process never owned.
- Acceptance: `IESEO_DATA_DIR` redirects state and instance scope; a second launch exits without an exception and brings the first window forward (`CrashResilienceTests`). A live double launch is checked in the harness.
- Size S · Risk LOW

Q-1 · An ended video shows an ended state (DONE on branch: 2 unit tests; live: button 재생 at the end, one Space plays from 0)
- Outcome: when a video ends with nothing to play next, the play button says 재생 and pressing it plays from the start.
- Evidence: P2 D-1, P5 D-4. Code: `MpvMediaEngine.cs:697` sets `keep-open=yes`; the end-file event reaches only `OpenFailureWatch` (`:552-554`) and `IsPaused` is never set on a natural end; `PlaybackSession.Chrome.cs:253` copies `Engine.IsPaused` to the button; `Chrome.cs:70-88` handles the end without touching it. The first Space then sends `Pause()` and the second plays.
- Acceptance: the real engine adapter sets its paused state at a natural end (unit test on the adapter's end handling); the gating check is the harness: the play button name is 재생 at the end and one Space plays from 0. With a next item the 3 second offer still starts and is unchanged.
- Size S · Risk MEDIUM (playback state)

Q-2 · Space plays or pauses after a mouse click (DONE on branch: markup tests; a real mouse click is NOT VERIFIED here because the session is locked; UIA Invoke is not a mouse click and keeps focus like the keyboard path)
- Outcome: clicking a button in the player does not make the next Space press that button again.
- Evidence: P4 D-3 (P4, quoted); reproduced here: invoke 구간 시작, press Space, the mark is set again and playback does not pause.
- Decision: after a mouse click on a button of the main window chrome (transport bar, sidebar buttons; not sheets, dialogs or menus), keyboard focus returns to the stage. Keyboard activation (Tab then Space or Enter) keeps focus on the button, so keyboard users are not harmed (P5). Scope is decided together with Q-7b.
- Acceptance: a markup test that the stage can take focus and the click handler moves it; a harness check that Tab then Space still presses the focused button. A real mouse click on the locked session is `NOT VERIFIED`.
- Size S · Risk MEDIUM (keyboard behaviour)

Q-3a · The clip sheet says what the file will be (DONE on branch: banner reads the written file's Duration; live: 15-27 s range gave "키프레임 단위라 00:00:18 (선택한 구간 00:00:11)", real file 18.85 s)
- Outcome: the length shown for a clip matches the file.
- Evidence: P4 D-2 (P4, quoted): range 5 s to 15 s, sheet says 10 s, file 15.0 s starting at 0 (`ffmpeg -i`). Code: `ClipSave.cs:436-443` runs `-ss 5 -i src -t 10 -c copy -avoid_negative_ts make_zero`, so ffmpeg starts at the keyframe before 5 s (0 s) and `-t` adds the lead-in. The sheet already warns "키프레임 단위로 저장됩니다." (`UiCopy.cs:128`, asserted in `ClipSaveTests.cs:51`) without numbers.
- Acceptance: for stream copy the sheet and banner state the real start and length from the file (probe) and not the range; test on the text builder; harness check on the real file.
- Size S · Risk LOW

Q-3b · Exact-cut clip format (DONE on branch: 519 tests; real ffmpeg on the 40 s test video: range 7.5 s gave an exact file of 7.5 s (h264 + aac) and a copy file of 11.7 s; the button row was measured inside the sheet width after the label was shortened to 정확히; saving from the UI with the new format was not run because it writes into the default Videos folder)
- Outcome: a clip that starts and ends where the user chose, at the cost of re-encoding.
- Evidence: same as Q-3a. `ClipFormat` has only `StreamCopy`, `Webp`, `Gif` (`ClipSave.cs:35`). The shipped ffmpeg has `libx264` and `aac` (checked with `ffmpeg -encoders` on the installed build); `package-release.ps1:195-211` asserts only `libwebp` and the gif muxer.
- Decision: a fourth format "정확히 자르기" (mp4, h264 + aac), offered beside the fast copy. Stream copy stays the default until the new format has passed; the user's wish for an accurate clip is met by the choice, not by silently changing the default.
- Acceptance: the package script fails if `libx264` or `aac` is missing; for the test video the exact-cut file duration is within 0.5 s of the range (ffmpeg on the real file); `FileName`, format buttons, `ClipFormats` and README updated.
- Size L · Risk MEDIUM (file output, new format)

Q-4 · Range and mark feedback (DONE on branch, label width fixed under Q-12: tests, live check of times on the bar, banner, Delete and the cleared state; menu item and tooltip by UIA only)
- Outcome: the user sees the start and end they set, is told when a mark is set, and can remove the range.
- Evidence: P4 D-1 (no way to clear; labels stay green; P4, quoted), P2 D-9 (a mark gives only a colour change), P2 first-use confusion about 시작/종료/반복.
- Acceptance: the range shows as times; setting a mark shows a short message; a clear action exists in the menu and as a key chosen from keys not already used (I, O, L, R, M, V, Space, arrows, F11, Enter, Esc, Ctrl+Shift+C) and listed in README. Answers via harness text and a screenshot.
- Size S · Risk LOW

Q-5 · YouTube sheet corrections (DONE on branch: live check of button state, names and Tab order)
- Outcome: no action is offered that cannot work, and each row is readable by assistive technology.
- Evidence: 텍스트로 저장 is enabled with an empty list (`p3\shots\s2-empty-export-win1.png`, shows it enabled beside "저장된 영상이 없습니다"); P5 D-7 (rows named `Row { Id = …, Title = … }`, list unnamed), P5 D-9 (Tab order puts 재생 last).
- Acceptance: with an empty list the button is disabled; row and list have names that read as the title; Tab order follows reading order; markup tests and harness.
- Size S · Risk LOW

Q-6 · Accessible names and states in the main window (DONE on branch: 505 tests, smoke walks the live tree and failed first on SidebarList and SkipCapsuleButton, then passed; live UIA dump shows names, item status and non-focusable repeat buttons; no screen reader used)
- Outcome: every control and slider has a spoken name; on/off state is available to assistive technology.
- Evidence: P5 D-1 (unnamed sliders, plus two nameless Tab stops each from the slider's inner `DecreaseLarge`/`IncreaseLarge` repeat buttons), D-2 (반복, 구간, 사이드바 state only by colour or fixed name), D-8 (URL box unnamed).
- Acceptance: a smoke step walks the visual tree and fails on an enabled `Button`, `Slider`, `TextBox` or `ListBox` without an automation name, and on slider repeat buttons that are Tab stops; toggle-like buttons expose state. Answers "is a name present", not "does a screen reader speak it well".
- Size M · Risk MEDIUM (shared XAML, slider templates; text-asserting tests may need updates)

Q-7a · One keyboard-focus look (DONE on branch: 509 tests; screenshot shows the seek fill turning lighter on focus; the volume slider could not be given focus through UIA, so its look is NOT VERIFIED live; menu row shot not taken)
- Outcome: wherever keyboard focus is, it can be seen, and a focused menu item is not confused with a checked one.
- Evidence: P5 D-3 (seek slider has no focus cue, volume slider a faint dotted line), D-5 (focused and checked menu items share a green fill).
- Decision: the user earlier asked to remove the white focus border on the seek slider, so sliders show keyboard focus without a border: the filled part of the track brightens while focused, with no handle and square corners kept. Buttons keep the white outer and dark inner rectangle. A checked menu item keeps its check mark and a different fill from the focused one. `README.md:9` ("keyboard focus uses a contrasting outline on controls and gauges") is edited in the same commit, and the earlier slider request is recorded as a Local rule in `.ai/PROJECT_CONTEXT.md` (it was only in the old roadmap).
- Acceptance: markup tests for the rule; harness shots of each state, read by eye.
- Size M · Risk MEDIUM (`App.xaml`, README, tests)

Q-7b · Sidebar and focus return by keyboard (DONE on branch: live: P opens the sidebar with focus on the first row, Esc closes it; quick-menu Esc focus return covered by markup test only)
- Outcome: the sidebar is reachable and closable by keyboard, and closing a panel returns focus to a sensible place.
- Evidence: P5 D-6 (opening the sidebar does not take focus, the list is not on the Tab path, Esc does not close it, no key), D-10 (focus lost after closing the quick menu with Esc).
- Acceptance: harness: Tab reaches the sidebar list; Esc closes the sidebar; after Esc from the quick menu focus is on a control of the main window. Decided together with Q-2.
- Size M · Risk MEDIUM (keyboard behaviour)

Q-8a · Menu wording and a guard (DONE on branch: 499 tests incl. MenuLabelGuardTests; live menu dump shows the new labels; HDR 자동/끄기 and 챕터 left as common names, 점프 초 became 이동 간격(초))
- Outcome: the same word means the same thing everywhere and common names are Korean words with no unexplained abbreviations.
- Evidence: P2 D-3 (visible bar text 종료 = range end, menu 종료 = quit; the accessible names and tooltips of the bar buttons already say 구간 시작/구간 종료, `MainWindow.xaml:647-652`, so this is a visible-text change), D-6 (CC, HDR 자동/끄기, I/O 먼저, 챕터, 스킵, 점프 초, 배속 1.0x), D-10 (파일열기 / 파일 열기 / 열기…); P4 D-4 (맞춤 in three places, 화면조정 vs 화면 맞춤), D-5 (speed items without ×), D-7 (I/O 먼저 changes label; P4, quoted), 점프 초 vs 이동 간격 (P4, quoted), status line `SW 폴백 · AV1 · Opus` (P5 D-14).
- Decision: Korean words first with the abbreviation in brackets where it is the common name; the menu item `종료` becomes `프로그램 종료`; the bar's visible 시작/종료 become 구간 시작/구간 끝. README label text and the asserting tests (`UiCopy`, `SeriesOnTokenTests`, others found by search) are updated in the same commit.
- Acceptance: a guard test lists the menu labels and fails on a duplicated label or a bare abbreviation from a short list; README matches the code. Answers "do the strings agree", not "is the wording good" (evaluators judge that).
- Size M · Risk MEDIUM

Q-8b · Shortcut hints on every keyed action (DONE on branch: 501 tests incl. KeyHintTests; live tooltip check by UIA only)
- Outcome: every key that works is shown where its action is.
- Evidence: P4 D-8 (only CC V, 90도 회전 R, I/O L, 캡처 Ctrl+Shift+C shown; Space, arrows, M, I, O, F11 work without a hint; P4, quoted); `MainWindow.xaml.cs:1057-1129` lists the keys that exist.
- Acceptance: a test that every key handled in `OnPreviewKeyDown` appears as hint text on a menu item or in a tooltip, and the reverse; README rows updated.
- Size S · Risk LOW

Q-9 · Menu structure and disabled reasons (DONE on branch: 502 tests, smoke window PASS, live dump and screenshot of the grouped menu with grey reasons)
- Outcome: the 보기 menu is grouped, quitting is not next to YouTube items, and a grey item says what turns it on.
- Evidence: 32 flat items (first menu dump); P2 D-4, D-5; P4 D-9 (reason only as a hover tooltip on quick-menu tiles; P4, quoted). One definition, two instances is confirmed (`MainWindow.xaml:23, 111, 670`); the dynamic items are filled from the `*Menu.cs` files, which are in this item's write set.
- Decision: groups with separators and a submenu for the four YouTube items; `프로그램 종료` last behind a separator; no confirmation dialog for quitting (nothing is lost: the position is saved on exit); each disabled item shows its reason as grey text in the shortcut column and as a tooltip.
- Acceptance: tests on order and grouping; the R-1 smoke check (two equal menus) still passes; harness dump shows the reasons.
- Depends on Q-8a. Size M · Risk MEDIUM (`SeriesOnTokenTests.cs:220` asserts menu text)

Q-10 · First screen offers the three ways to start (DONE on branch: 520 tests; live on the dev build: the empty stage shows 파일 열기, 주소로 열기 and 유튜브 목록, and the UIA Invoke of 유튜브 목록 opened the sheet; real mouse clicks NOT VERIFIED; was APPROVED: P3 D-05 found the YouTube list only after three menu steps and the menu says 저장된 유튜브 while the sheet says 유튜브 목록)
- Outcome: someone who opens the app with nothing can find files, an address and the YouTube list without a menu.
- Evidence: only the first-screen picture and P2's praise of the single big button; P3's scenario S1 result is pending in its rerun.
- State: approved. The menu entry is renamed so the menu and the sheet use one name (done in Q-8a).
- Size S · Risk LOW

Q-11 · Series opened through the file dialog or a command-line file (DONE on branch: P1 D-1 and P2 D-2 confirmed as one defect; `Open` now loads the folder's videos as the episode list; live: E01 opened alone, 다음 화 enabled, "다음 화 (1) 취소" then E02 played)
- Outcome: opening E01 lists the folder's other episodes and enables 이전 화 / 다음 화, or the product says why not.
- Evidence: P2 D-2 (dialog route: only E01 listed, 이전/다음 화 grey); the argument route is in P1's rerun. The earlier "duplicate entry" claim is dropped (`p1` and `p2` sidebar shots show one entry).
- Acceptance: classify with P1's rerun and a harness run of both routes; fix only if the routes differ or the behaviour contradicts README.
- Size S–M · Risk MEDIUM

Q-12 · Readability of small controls (DONE on branch: seek slider UIA 36 px = 24 DIP tall (was 12 px), track still 4 px and square; disabled menu text contrast 3.54 -> 5.33 measured from saved pictures at the brightest pixel of one row; volume figure shows 100%; also found by eye: the range labels were clipped by fixed-width buttons, fixed)
- Outcome: the seek bar is easy to hit and grey text can be read.
- Evidence: P2 D-7 (seek slider 1896×12 px by UIA), P4 and P5 (low-contrast disabled text; contrast figures are the evaluators' visual estimates), P2 D-8 (volume figure `100` has no unit).
- Decision: the visible track stays thin and square; the clickable height grows (transparent padding); disabled text goes one step lighter; the volume figure gets a `%`.
- Acceptance: UIA rect of the seek slider at least 24 px tall; contrast measured from the saved picture with a script.
- Size S · Risk LOW

Q-13 · Save banners show where the file went (DONE on branch: 514 tests; live: a real stream-copy clip banner shows the keyframe line and the folder path on a second line; capture banner covered by test only; the test clip was deleted afterwards)
- Outcome: capture and clip banners carry the full folder path.
- Evidence: P4 D-6 (banner shows only `Pictures`; P4, quoted). Mark feedback moved to Q-4.
- Acceptance: banner text carries the full path (shortened in the middle if long); harness text.
- Size S · Risk LOW

Q-14 · Evaluation rounds (round 1 done, round 2 below, round 3 in progress)
- Outcome: a scored table from five new evaluators.
- Acceptance: all five at least 90, each score with evidence; anything under 90 becomes a new item; at most three rounds, then the run stops and reports the gap. A pass means a pass on the observed items with the `NOT VERIFIED` list attached; it does not claim the product would score 90 with real people.
- Size M · Risk LOW

Q-15 · YouTube list feedback (from P3's rerun) — **DONE on branch** (duplicates, no-link hint, loading notice with wait cursor, export summary naming folder and failed titles + 폴더 열기). Live: messages seen in the sheet; a YouTube open from the menu finished and played. The loading notice itself is NOT VERIFIED: the UI thread is blocked while it shows, so the harness cannot capture it.
- Outcome: the sheet and the player say what is happening with a link.
- Evidence: P3 D-01 Korean titles shown as replacement characters (FIXED on branch: yt-dlp ignores `PYTHONUTF8` here; `--encoding utf-8` added to the three commands whose text is read back, live check shows 강남스타일; a guard test lists them); D-02 adding a link already listed says only "0개를 목록에 추가했습니다."; D-03 `hello` shows no message and an older status stays; D-04 pressing 재생 shows a black screen, a pause icon and `watch?v=…` for 5 to 31 s with no "불러오는 중"; D-06 a mixed export says "2개 저장, 1개 실패" without which video or where, and has no button to open the folder.
- Acceptance: duplicates say "이미 목록에 있습니다"; text with no link says so and clears an older status; the main window shows a loading state for a YouTube open; the export summary names the failed titles and the folder and offers 폴더 열기. Tests on the message builders; harness for the loading state.
- Size M · Risk LOW

Q-16 · Resume notice, speed shown, sidebar rows (from P1's rerun)  (DONE on branch: 517 tests; live: reopening at 6 s shows "이어서 재생 · 00:00:06부터", speed 1.1x shows next to the time in a screenshot; the sidebar heading style for recent series is covered by markup test only, no recent series existed to look at)
- Outcome: the viewer is told when playback resumes, sees the current speed, and the sidebar separates headings from files.
- Evidence: P1 D-5 (no "이어서 재생" notice after reopening a file at 21.7 s), D-7 (no current speed on screen; menu says `배속 2.0x` but its items `2.0`), D-4 (the heading row `최근 / 시리즈` and a folder row look like episodes).
- Acceptance: a short notice names the resumed position; the speed shows next to the time when not 1.0; heading rows are styled apart from files. Harness shots.
- Size S · Risk LOW

Q-17 · Intermittent ignored seek keys after an episode change (investigated: NOT reproduced with posted keys, 5 trials at 0 to 2 s after a title change all moved 10 s; likely cause is focus left on a slider after a click, where arrows nudge the gauge by one step; fix: focus returns to the player when the mouse is released on the seek or volume slider; real mouse NOT VERIFIED)
- Evidence: P1 D-3 (Right pressed after a title change moved 1 s or nothing). May be the harness (posted keys) or a real focus or position-sync problem.
- Acceptance: reproduce in the harness with a delay and without; fix only if it reproduces with real key handling; otherwise record as a harness artifact.
- Size S · Risk MEDIUM

### Superseded or dropped

- R-5 (focus policy) → Q-7a, Q-7b. R-6 (UI polish) → Q-8a to Q-13, now that a defect list exists. R-7 (scenario scoring) → Q-14, done by persona runs instead of self-assessment.
- R-10b (speech-to-text) stays proposed and untouched: it needs its own approval and a large download decision.
- Not changed on purpose: the YouTube sheet keeps its light yt2txt look (user decision 2026-12-15; replaced on 2026-12-30: it stays dark like the other windows, as it has been since #80). The Open-URL dialog keeps its hint drawn in white (user rule recorded in the README); the evaluators' note that it looks like typed text is a known trade-off.
- Not covered by evaluators and left `NOT VERIFIED`: real mouse, hover tooltips, wheel, drag-and-drop, speech-to-text, a real screen reader, GPU decoding differences, long videos.

### Order and conflict map

Write sets (two items never write one file at once):
- Core playback and engine adapter: Q-1. Clip code and sheet text: Q-3a, Q-3b, Q-4. YouTube sheet files: Q-5.
- Main XAML, `App.xaml`, `UiCopy.cs`, the `*Menu.cs` files, README and the label tests: Q-2, Q-6, Q-7a, Q-7b, Q-8a, Q-8b, Q-9, Q-11, Q-12, Q-13. These are done by the Manager one after another.
- Done in order: Q-0, Q-1, Q-5, Q-3a, Q-11, the title encoding fix, Q-15, Q-4, Q-8a, Q-8b, Q-9, Q-6, Q-7a, Q-2, Q-7b, Q-12, Q-13, Q-16, Q-17, Q-3b. Remaining run order: Q-14.

### Round 2 result (five new AI evaluators, run in parallel on one locked desktop; scores are from AI agents, not people)

| Persona | Round 1 | Round 2 |
|---|---|---|
| P1 | 61 | 62 |
| P2 | 64 | 65 |
| P3 | 66 | 67 |
| P4 | 63 | 49 |
| P5 | 59 | 62 |

- No persona reached 90. Reports: `%TEMP%\ieseo-qa\sessions\r1..r5\REPORT.md` (P3's agent could not write its file; its report was returned in chat).
- Real defects found and fixed on the branch: P4 D-1 blocker (saving with 정확히 or webp froze the window: ffmpeg's stderr pipe was read only after exit, and the call ran on the UI thread; now drained while it runs, run on a worker thread, a "저장하는 중" banner shows; live: a 23 s webp took about 26 s and the window kept answering); P4 D-2 (a second save with the same name overwrote the first; now " (2)" is added); P4 D-7 (구간 시작/끝 표시 had no menu entry or key hint; added with I and O); P1/P2/P5 sidebar list for a lone file (the folder's videos now list); P3 loading notice for YouTube (also after an automatic next) and failure reasons in the export summary; P5 readable slider values and menu reasons for screen readers, Esc from the sidebar toggle; P2 how to clear a range (hint on the second mark).
- Not reproduced and probably a harness effect: P1 D-2 and P5 D-3/D-4 (keys dead, sheet opens without focus). Five agents shared one desktop, so the app window was not the active window; with the window inactive, posted keys did not act in a fullscreen test here either. Round 3 runs one evaluator at a time.
- Left as decided or out of reach: slider focus look (user rule: no border); YouTube load time of 13 to 50 s (yt-dlp and network); the light sheet skin (user decision, replaced on 2026-12-30: dark); quick-menu tile names without spaces (tile width).

### Round 3 and calibration runs (AI evaluators, one at a time on an idle desktop; same scenario files `%TEMP%\ieseo-qa\personas\P1..P5.md` for every condition)

Conditions: `s` = dev build, first run; `b` = baseline build (`app\`, before this run's changes); `d` = dev build, repeat. The dev build in `app-dev\` must not change until all runs are done.

| Persona | s (dev) | b (baseline) | d (dev repeat) |
|---|---|---|---|
| P4 | 69 | 48 (2 blockers: webp and gif saves freeze the window) | 65 (A20 B10 C9 D10 E10 F6; 1 major: Tab-focused buttons take Space/Enter, probably the tool's posted Tab key; 10 minor) |
| P1 | 67 (A21 B10 C9 D10 E11 F6; 2 major: Space re-presses a focused chrome button, Space and arrows dead after Enter in the sidebar; 8 minor) | 48 (A13 B9 C8 D9 E6 F3; 6 major: lone file shows no series, auto-next does not fire, video end state stuck, Space dead in list, Space re-presses a focused button, duplicate sidebar rows; 9 minor) | 70 (A22 B11 C10 D10 E11 F6; 2 major, the same two as s1: Space re-presses a focused chrome button, Space dead in the list after Enter; 10 minor) |
| P2 | stopped by the user at 23:31 before it finished (no score; folder emptied) | not run | not run |
| P3, P5 | not run | not run | not run |

- Stopped by the user on 2026-12-15 21:13; RESUMED at 22:36 on the user's request ("테스트 계속"). The d4 folder was emptied first. One evaluator at a time. Queue order: d4 (stopped, redo) → s1, b1, d1 → s2, b2, d2 → s3, b3, d3 → s5, b5, d5. Sessions use folders `%TEMP%\ieseo-qa\sessions\<name>` (`s3/b3/d3\out` and `s4/b4/d4\clips` already exist).
- STOPPED AGAIN by the user at 23:31 ("테스트 중지") while s2 was running. Done before that: P4 s 69 / b 48 / d 65, P1 s 67 / b 48 / d 70. Resume only on request; next in the queue: s2, b2, d2, then P3, P5. No QA process is left running.
- 2026-12-16 02:20: the user asked to resume the tests when a merge is detected in the `seahare` worktree (branch `linjingzhu/force-show-near-end`, uncommitted fullscreen-chrome work). A watcher (`%TEMP%\ieseo-qa\tools\watch-merge.sh`, a personal script with local paths; its copy was removed from `.ai/reports/qa-harness/tools` by the code review of 2026-12-17) polls `origin/stable` and the PR state every minute. Meanwhile `origin/stable` had moved by #67 (QuickTime-style silver skin, rounded window, floating hover controls) and #68; this branch now contains them (merge `64f3687`, 526 tests pass). **Consequence for the calibration:** the runs so far (P4 and P1) used the old green skin, so they no longer describe the product on `stable`. When the merge lands, merge `origin/stable` again, build a new baseline (stable as it is) and a new dev build (stable plus this branch), and rerun the queue from P2 on the new pair; the old P4 and P1 numbers stay as the record of the old skin.
- Findings from s4 not yet handled (collected for after the runs): the copy format gives 15 s for a 10 s range and the sheet shows no expected length; the view menu is cut off at the bottom of the screen; quick-menu tile names differ from menu names; no progress bar for webp/gif (11 to 14 s); the speed list lacks 0.1 steps; a volume drop to 0 % seen once (cause unknown, possibly the automation).
- Handled while the runs went on (source only, not in the `app-dev` build the evaluators use): the view menu cut-off (s4 and d4 both saw it; cause: the popup is capped at 1252 px at 166 % scale and the template had no ScrollViewer; `658c312`); the copy-format notice now says the length can differ and points to the exact format (`f88fd34`). d4 also named: loop on/off shows only a colour change; capture default folder is Pictures while clips go to Videos\구간; folder name shows only its last part after a change; no capture-done text found (not confirmed). Not reproduced: the "원본복사에서는 꺼짐" hint staying visible in exact mode (read 0.4 s after the click; the hint is collapsed in code).
- Calibration so far: P4 dev 69 and 65, baseline 48. The two dev runs differ by 4 points, with 2 and 1 major defects. P1 dev 67, baseline 48 (6 major against 2). P1 repeat 70 (2 major), so P1 dev is 67 and 70.
- Possible leak: the b1 report mentions "the latest commit's double-click focus return", though the brief forbids reading sources or git. Its transcript file could not be read, so how it knew is not established (likely the recent-commit list in the context a spawned agent is given). Every cell sees the same kind of context, but a run is not blind to the fixes; the d1 prompt now forbids opening the repository or git.
- s1 findings handled: after a double-click on a sidebar episode focus now goes back to the player, and Space in the list plays and pauses (`b9f44b6`; a real defect for mouse users, the evaluator saw it through Enter). The "Space presses the focused button" case is by design for keyboard users; a real mouse click already returns focus to the player (`MainWindow.Focus.cs`), UIA Invoke does not, so that part is probably the tool. Not handled yet: sidebar heading is the folder name and an extra "이어보기 · file" row repeats a file; the speed badge is small and shifts the start/end/loop buttons; no end-of-video notice; quick-menu tile names differ from menu names (left as decided: tile width).
- Validity note: scores are from AI agents, not people; one run per cell is a sample of one. A pass needs the major-defect count shown beside the score.

### Round 4: new skin (after #67, #68, #69 reached `stable`)

PR #69 (`seahare`, `force-show-near-end`) merged at 2026-12-16 02:19 KST, so the watcher fired and the tests resumed. This branch now contains `stable` `aeb6281` (merge `7353944`; 528 tests pass). The product looks different now: silver accent, a floating controller (rewind, play, fast-forward, volume, time, 보기) and a floating caption pill, both hidden after 3 s of playing; with media open there is no stop, 시작/끝/반복, file opener or playlist button on screen, and the playlist is hidden. The old P4 and P1 numbers above describe the old green skin only.

Conditions on the new skin (builds in `%TEMP%\ieseo-qa`): `app-base2` = `origin/stable` `aeb6281` exactly; `app-dev3` = that plus this branch (menu scroll, copy-format notice, sidebar focus, and everything before). The evaluators' brief has a new section describing the floating controller and how to capture it (`Shot-Popups`). Scenario files are unchanged; where a scenario names a button that is gone the evaluator records "not on this screen" and looks for the key or menu path.

| Persona | s (new dev) | b (new baseline) | d (new dev repeat) |
|---|---|---|---|
| P2 | **59** (A21 B8 C9 D9 E7 F5; 5 major) | **57** (A21 B8 C9 D10 E5 F4; 4 major; the 03:00 report said "starting" but it was launched only at 08:40) | **65** (A26 B7 C11 D11 E5 F5; 4 major; first run with the `Real-Shot` tool, on `app-dev3`) |
| P2 e2 (latest build `app-dev4`, 09:47-09:57) | **70** (A23 B11 C10 D10 E10 F6; 2 major, no blocker) | | |
| P3 e3 (`app-dev4` with the e2 fixes, 10:04-10:21) | **65** (A22 B11 C8 D9 E9 F6; 3 major, no blocker) | | |
| P5 e5 (`app-dev4` with the e2 and e3 fixes, 10:28-10:38) | **65** (A23 B9 C9 D9 E10 F5; 4 major, no blocker) | | |
| P1 e1 (`app-dev4` with the e2, e3 and e5 fixes, 10:44-10:57) | **66** (A21 B10 C9 D10 E10 F6; 3 major, no blocker) | | |
| P4 e4 (`app-dev4` with the e2, e3, e5 and e1 fixes, 11:00-11:12) | **70** (A26 B10 C10 D7 E11 F6; 4 major, no blocker) | | |

- Queue: s2 (done), b2, d2, then P3, P5, then P1 and P4 again on the new skin. One evaluator at a time. `app-dev3` stays frozen until the queue is done; fixes found meanwhile go into source only.
- s2 majors: D-1 the big empty-stage "파일 열기" label was white on silver (1.52:1) - a real defect, also present in `stable`, fixed in `a8203d6` (source only; `app-dev3` still has it); D-2 no stop once media is open (stable's design, #67); D-3 no end-of-video notice, auto-next without notice, caption pill shows only the app name; D-4 range marks are only a thin tick with no notice when marking or clearing; D-8 the 보기 menu has 32 lines with unclear terms. Minor: close and quit are immediate (D-5), empty-screen play/stop do nothing (D-6), names differ between screens (D-7), no volume % on the controller (D-9), seek bar overlaps the buttons by 15 px so its hit area is about 8 px (D-10), small quick-menu text and "빨리감기" jumps 10 s (D-11).
- Design-level findings on `stable` (no stop on the controller, hidden range controls, thin seek hit area, no end notice) are not mine to override; they go to the user.
- The scores are from an AI agent, not a person; one run per cell.
- b2 majors (stable as it is): the big 파일 열기 label white on silver (1.52:1); a video that ends gives no notice and the play button keeps the pause look; 다음 화 is disabled and auto-next does not start although E02 and E03 sit in the same folder (stable's folder-episode gap, which `PlaybackSession.FolderEpisodes` already closes on this branch); the 보기 menu has about 30 rows with unexplained terms. b2 and s2 land within 2 points (57 and 59), so on the new skin this branch's earlier changes did not move the score; that is the expected result, they were made for the old skin.
- **Found by me on a real screen (08:44-08:52), not by an evaluator:** the native video panel paints above the WPF content of its own window (airspace), so the 구간 저장 sheet, the capture and clip banners, the skip capsules, the 다음 화 capsule, the subtitle sheet and the skip-seconds sheet exist in the UI tree and the screen reader reads them, yet nobody sees them. Evidence: with the clip sheet open, UIA read `ClipStartText 00:00:25` and `ClipPreviewName Show.S01E01_000025-000040.mp4`, and a screen capture of the window showed only the video and the floating controller; the same on the old skin build (`app-dev`) and on the new one, so it is long-standing, not caused by #67. The evaluators' window capture (`PrintWindow`) cannot show it either, so every earlier round passed these features on UIA alone (they were on my NOT VERIFIED list as "banners as pictures"). This explains the P2 findings "no notice when marking a range" and "no end-of-video / next-title notice".
- Fixes in source (not in `app-dev3`, which stays frozen): an overlay popup (first one transparent window over the picture, now five small popups, see the next bullet; subtitles stay out because mpv draws them) in `MainWindow.Overlay.cs`; a checked menu row shows only a check mark (its fill was 1.6:1, the hover fill 1.5:1, so the two could not be told apart); a disabled row dims its name only, so the hint that says what turns it on rises from 3.7:1 to 6.3:1; an end-of-video banner when no next title is offered. Tests 529 -> 536.
- **Overlay popups, second form (found while checking the first on a real 4K screen, 09:00-09:40; each measured before and after):**
  1. A single picture-sized transparent popup is cut by WPF to about 6.2 million pixels (3840x1620 here). A maximized or fullscreen 4K stage is about 8 million, so the sheet was clipped and, maximized, the popup landed on the monitor to the left (x=-3840). Fix: five content-sized popups (top centre, bottom right, top right, right, centre) placed by `PlaceOverlays()` relative to `PlayerRoot` and inside the stage padding.
  2. A popup pixel with alpha 0 lets the mouse through: `WindowFromPoint` over the "다음 화 >" and "취소" buttons (transparent background) returned the video panel, so a click did nothing. Fix: `Background="#01000000"` on `NextCtaPanel`; the probe then returned the popup window for all 15 and 9 points, and real clicks on 취소 (auto-next stayed cancelled) and on "다음 화 >" (opened E02) worked.
  3. Tab never crossed into a popup window: with the clip sheet open it cycled only the seek bar, the buttons and the volume. Fix: `EnterOverlayWithTab` plus `TabNavigation=Cycle` on each layer; Esc closes the sheet and focus returns to the main window.
  4. The capture sheet at the top right covered the quick menu and the window buttons. Fix: its top margin is at least the caption pill's bottom edge.
  5. Without a picture-sized popup there is no dim behind the clip and skip-seconds sheets. A click on the picture now closes them (hooked on the native panel's `MouseDown` and on `Video_Click`); verified with a real click: the sheet closed and the playback time did not change. This is a visible design change.
  6. WPF draws a popup at the scale of the monitor the popup window was created on. Here the primary monitor is 150%, the left one about 100%, so a maximized window (origin on the left monitor) or one dragged half across opened sheets at two thirds size. Fix: `MatchPopupScale` (scales the layer by window scale / popup scale). Measured: capture sheet 546x474 px at x=100, 546x474 at x=-300 (was 364x316), correct size and centred when maximized.
  7. Not fixed: the floating caption pill (`CaptionPopup`) has the same problem when the window straddles two monitors of different scale (at x=-300 it was drawn at `-2646,128,2646,81`).
- The adversarial reviewer found no blocker in the first form; it raised the Tab gap (confirmed, fixed above), the resize-strip overlap and layer resize lag (fixed), and test gaps for the end notice (3 tests added). It claimed the banner folder button could not be clicked; that is wrong, code-behind switches `IsHitTestVisible` with the folder link.
- Tests 536 -> 553; Release build 0 warnings, 0 errors.
- **e2 (P2 on the build with the five popups, an AI agent, one run):** 70 points, the first score at 70. Majors: D-1 the 보기 > 사이드바 row and the P key did nothing while a video is open, D-7 no visible way to see or undo a range mark (the marks are 2x2 px ticks; the Delete hint came only after the second mark). Minors: D-2 the "다음 화 (0)" capsule stayed after rewinding during the countdown, D-3 no stop, D-4 close quits at once and reopening starts from the beginning (the start sheet was off in the test setup), D-5 names differ between screens, D-6 icons without words, D-8 the cancel next to the capsule does not look like a button, D-9 Space after a UIA-opened menu re-opens it (a tool artifact, known), D-10 a 33-row menu with jargon, D-11 no explanation of "주소로 열기"/"유튜브 목록". What it praised: all text at 5.6:1 or more, 66x66 px buttons, the reasons beside disabled rows, the range hint, the "영상이 끝났습니다." notice. Seek-bar click and drag could not be observed (tool limit, not scored).
- **Fixed after e2, verified on the real app (source only, `app-dev4` carries them):** D-1 the 사이드바 row is greyed out while media is open with the reason "영상 없을 때만", and P shows "재생 중에는 재생목록을 쓸 수 없습니다." (the panel stays hidden, as README records; `IsImmersive` replaced `_fullscreen` in `ApplySidebar` in #67 and the row was never updated). D-2 `SeekRelative` and `SeekAbsolute` reset `_endedHandled` but not the running offer, so the capsule stayed at "(0)" and, on reaching the end again, the next title opened with no 3 s window; now `AutoNextOffer.Withdraw()` drops the offer (a cancel the person made is kept). D-7 part: the Delete hint now follows the first mark. Tests 553 -> 559.
- **Not changed, for the user:** the range ticks stay 2x2 px (`SeriesOnTokenTests` pins `Width="2" Height="2"`; a taller tick would help D-7 but is a visible design change), no stop (D-3, README #67), D-8 cancel look, D-10 menu wording and length.
- **e3 (P3, an English learner who uses YouTube lists; an AI agent, one run):** 65 points. Majors: D-1 a YouTube video cannot show or pick subtitles while playing (the 자막 row is greyed out "파일 영상에서만" yet 자막 표시 is on and 자막언어 says "선택할 자막이 없습니다." although the saved text shows a manual subtitle exists), D-4 the list sheet is four menu levels deep while a video plays (보기 > 유튜브 > 저장된 유튜브 > 유튜브 목록 열기…, mixed with a setting and video titles; no button on the controller), D-5 Tab did not reach a row's play and remove buttons. Minors: loading text stays after the picture shows (D-2), a skip capsule on a 19 s YouTube video (D-3), ids shown as titles for about 14 s (D-6), rejected lines dropped without a word (D-7), the invalid-input hint 600 px from the box (D-8), different names for one thing (D-9), the clear-list confirmation without a way to cancel (D-10), a status line "SW 폴백 · AV1 · Opus" (D-11), the save result names only the folder (D-12), "저장된 영상 2개" cut off (D-13), close request ignored while the sheet is open (D-14), the UI Automation tree dropping row buttons and a sub-menu walk that hung (D-15).
- **Checked after e3 (mine, on the real app):** D-5 is not a fixed tab order problem. The rows are rebuilt whenever a title arrives, which removed the focused button; WPF then moved focus to the window and Tab started over. Now focus is put back on the same button after the rebuild, at `Background` priority (WPF re-checks focus at input priority when the focused element is removed and undid an earlier restore, shown by a log of `Focus()` returning true while nothing was focused afterwards). Confirmed by the focus ring on the first row's play button after both titles arrived. UI Automation does not report that focus for the rebuilt buttons, so a UIA-only check reads "none" (D-15 is probably the same effect). D-13 fixed: the count moved above the buttons. D-14 is the sheet being a modal window: a close request to the main window waits for it (harness artefact, not what a person sees when they press X on the sheet). Tests 559 -> 561.
- **Not changed, for the user (e3):** D-1 showing YouTube subtitles in the player is a feature, not a fix; D-4 where the list sheet should live while a video plays (README #67 removed the list button from the controller); D-2, D-3, D-6 to D-12, D-15 not looked at.
- **e5 (P5, a keyboard and screen-reader user; an AI agent, one run):** 65 points. Majors: D-1 with a video open Tab from the window never entered the floating controller or the caption pill (the evaluator sent posted keys, so it flagged this as unconfirmed); D-2 no focus ring on the sliders; D-3 the arrow keys mean different things inside a slider (0.1 s, volume 10 %) and on the stage (10 s, 5 %); D-4 after Esc on the quick menu, the list sheet, the URL dialog, closing the sidebar with P, or Enter in the sheet, focus sits on the window instead of the control that opened it. Minors: subtitle hidden behind the controller while paused, the list sheet is light-themed, low contrast and no reason on some greyed rows, names differ between the quick menu and the menu, dotted 1 px focus on the sidebar and quick menu, Enter on an empty address does nothing, an intro capsule on a 19 s YouTube video, nameless slider thumb and "값 줄이기/늘리기" helpers in the tree, the list sheet 30 px taller than a minimum-size window, Home/End do nothing in menus.
- **After e5 (mine, on the real app):** D-1 was real: Tab never crosses from the window into a popup window, the same gap the sheets had. Now the first Tab (Shift+Tab: the last control) goes to the caption pill while it shows (퀵메뉴, 최소화, 최대화, 전체화면, 닫기) and then the controller (재생 위치, 되감기, 재생, 빨리감기, 음소거, 음량, 보기), Tab cycles, and Esc returns focus to the window. While a video plays the controller hides after 3 s idle; the first Tab wakes it, and it stays while focus is inside (measured: idle -> hidden, one Tab -> on screen with the seek bar focused, 4 s later still there, Esc -> focus on the window and playback going on). Tests 561 -> 564.
- **Not changed, on purpose (e5):** D-2 the user asked in this session that the seek slider get no border-style focus; D-3 is the recorded rule that a gauge reached with Tab keeps its arrow keys (a click or drag on a gauge hands focus back to the player); D-4 the window taking focus after Esc is how Space and the arrow keys keep working, a design choice to confirm. Shift+Tab could not be tested (posted keys carry no Shift).
- **A test-environment note:** now and then a window of another program took the foreground while a check ran (seen in one of my captures, which I deleted unread). The player closes its popups when it is not the active window, so such a check reads "controller gone"; runs where the app kept the foreground are the ones reported.
- **e1 (P1, a young heavy user; an AI agent, one run):** 66 points. Majors: D-1 after using a controller button or the menu, focus stays on that button and Space presses it instead of toggling playback, and with the seek slider focused the left arrow does nothing; D-2 the playlist cannot be opened while a video plays (the 사이드바 row is greyed with the reason, and the empty-screen list shows one "이어보기" line, not the series); D-3 the controller covers the subtitle while paused. Minors: Esc cannot cancel the next-title countdown, names differ between the menu and the buttons, no file name in the title bar, subtitle sheet wording, a clipped tooltip, one menu that did not close. Worked: play and pause, 10 s arrows, volume and mute, subtitles on and V, speed toast and badge, fullscreen by button, F11, Enter, Esc and menu, resume after quitting, auto-next with its 3 s countdown and cancel.
- **After e1:** D-1 is partly the test tool (UI Automation's Invoke does not move keyboard focus, whereas a real mouse click on a chrome button hands focus back to the player; recorded as a known artefact) and partly the rule that a gauge reached with Tab keeps its arrow keys; nothing changed. D-2 is the README #67 rule (panel hidden while media is open); the third evaluator to name a missing way to a playlist or list while playing, so it is put to the user as a decision. D-3 fixed: mpv `sub-margin-y` 22 -> 70 lifts text subtitles above the controller; measured on a real-screen capture of a paused frame, the subtitle line now ends above the controller's top edge (it was overlapped before). Tests 564 -> 565.
- **Independent review of the working tree (adversarial reviewer, code pasted into the prompt after two runs hit its turn limit before any report):** one real defect, fixed in `5f4c691`: the new Esc rule for the floating chrome ran before the cases that close a sheet, so a sheet opened from the menu (focus stays on the controller's 보기 button) needed two Esc presses; confirmed fixed on the real app (one Esc closes it with focus on the seek bar). A nested tab stop could trap Tab; Tab now prefers the control that holds focus itself. The YouTube list focus-restore points were checked against the code and are already handled; the others were minor or older than this branch.
- **e4 (P4, a user who loops and clips parts of a video; an AI agent, one run):** 70 points. Majors: D-1 the same capture feature opened as a dark sheet at the top right from 보기 > 캡처 but as a separate light "화면캡처" window with a red close button from the quick menu; D-2 loop-on shows only as a menu check and a faint band (the controller has no 시작/끝/반복 and there is no notice when the loop is switched on); D-3 Space after a menu choice reopens the menu (UI Automation Invoke does not move keyboard focus, a known tool artefact; Esc then Space works); D-5 the quick menu and the 보기 menu name and group the same things differently ("화면조정" and "화면 맞춤", "화면캡처" and "캡처", "파일열기" and "파일 열기…"; the aspect-ratio list only in the quick menu). Minor: D-4 quick-menu tiles are greyed with no reason. Worked: a loop of 5.5 to 15.2 s read off the on-video timecode; clip saves without freezing and duplicates numbered (2), (3); lengths checked with ffmpeg (10.00 s, gif 9.97 s, webp 9.96 s, copy 15.10 s); a capture PNG saved. Its Ctrl+Shift+C sent only "C" (speed 1.1x), a tool limit.
- **After e4 (mine, on the real app):** D-1 fixed. `ShowQuickCaptureWindow` re-hosted the capture sheet in its own `Window` to get round the video panel; the sheets are popups now, so that detour only made a second look. The tile calls `OpenCaptureSheet()` like the menu. Verified with a real click on the tile (the window under the pointer was the app's): a 546x474 dark sheet at the top right, no extra window, and Esc closed it. Tests 565 -> 567. D-3 is the artefact above. Not changed: D-2 (a loop toggle on the controller is a design decision, the README says the controller drops 시작/종료/반복), D-4 and D-5 (menu wording is pinned by README wording rules; put to the user).
- **Round 4 summary (five personas, one run each, on the new skin):** e2 70, e3 65, e5 65, e1 66, e4 70; mean 67; none reaches 90; the best cell has 2 majors, the others 3 or 4. The same-build repeat noise measured earlier is about 6 points, so the spread between personas is not larger than the noise. The remaining majors are mostly design decisions (no stop, no playlist while playing, 2x2 range ticks, loop toggle, menu naming, YouTube subtitles) that need the user.
- **Round 5: the user's decision "권장안 대로 진행" (2026-12-16, after the round 4 report).** The user approved the recommended defaults of the decision table, so these README rules changed (visible design changes; nothing merged):
  1. The playlist opens beside the picture while a video plays in a window (사이드바 row or P); only fullscreen hides it (`PlayerShell.SidebarAvailable`). README #67 "hidden while media is open" is superseded. The row's reason in fullscreen is "전체화면에서는 불가" and P says so in a banner. Checked on the running app with a window-only capture: the picture narrows to the left and the three episodes list on the right with the current one marked.
  2. I/O ticks are white, 2 px wide and 12 px tall (were 2x2 px in the accent colour); `SeriesOnTokenTests` pin updated. Checked on a render of the controller popup: two white marks cross the seek track with the loop band between them.
  3. 보기 menu: **정지** is the first row (pause and back to 00:00:00; greyed with "영상을 먼저 여세요" until media is open) with a separator under it; the controller still has no stop button. Checked: the row listed first, and using it set the time to 00:00:00 and the play button to 재생.
  4. Repeat notices ("구간 반복을 켰습니다." / "파일 반복을 켰습니다." / "반복을 껐습니다.") from `ToggleLoopRange` and `TogglePlaybackLoop`, so L, the row and the button all say it. Not done: a loop toggle on the controller (the README says it drops 시작/종료/반복). Checked on a render of the banner popup.
  5. YouTube subtitles: the table named it a new feature with a fallback; I applied the fallback (showing them in the player is still undone): 자막 표시 is greyed out for a YouTube video ("유튜브는 자막 불가", shown unchecked) and V shows "유튜브 영상에서는 자막을 쓸 수 없습니다." Source-level tests only; no YouTube video was opened.
  6. **유튜브 목록 열기…** is a top-level 보기 row after 폴더 열기; the second copy inside 저장된 유튜브 was removed. Checked: the row opens the 유튜브 목록 sheet.
  7. The subtitle lift (`sub-margin-y` 70) stays.
  Tests 567 -> 573. During these checks the foreground belonged to another program (a chat app of the user's) for several minutes, so real-screen captures were not possible; I did not take the foreground from it. The checks above used window-only captures (`PrintWindow`) and UI Automation, which do not need the foreground.
- **Round 5 evaluation (f1 to f5; AI agents, one run per cell, `app-dev4` = commit `b1f0ed7`):**

  | Session | Persona | Score | A / B / C / D / E / F | Majors |
  |---|---|---|---|---|
  | f1 | P1 | 72 | 23 / 11 / 9 / 12 / 11 / 6 | 3 |
  | f2 | P2 | 70 | 25 / 10 / 8 / 11 / 10 / 6 | 3 |
  | f3 | P3 | 68 | 20 / 10 / 10 / 11 / 11 / 6 | 2 |
  | f4 | P4 | 75 | 26 / 11 / 11 / 10 / 11 / 6 | 0 confirmed (11 minor) |
  | f5 | P5 | 67 | 24 / 9 / 9 / 10 / 10 / 5 | 3 |

  Mean 70.4 (round 4: 67.2). The 3-point gain is inside the roughly 6-point same-build noise, and the method differs (see below), so it is not evidence of improvement. None reaches 90; the target is **not met**.
  - **Method change:** the five ran at the same time, each on its own copy of the media (`media-f1` to `media-f5`), with no real mouse, no real keyboard and no screen capture (`Real-Shot`/`Real-Click` banned): the user's own program held the foreground, so only window messages, UI Automation and window-only captures (`Shot`, `Shot-Popups`) were used. Rounds 2 to 4 ran one at a time with real-screen captures.
  - **Majors, by what they are:**
    - f2 D-2 (the controller has no labelled stop, playlist, file or range buttons; they sit in the unlabelled ≡ menu of 35 rows), D-3 (jargon in the 보기 menu: HDR 자동/끄기, 챕터, 연결 장치로 재생, 배속, 구간), D-13 (after a range mark the only clearing hint was the Delete key). Design and wording decisions, except D-13 (fixed below).
    - f1 D-2 and f5 D-1/D-2 (slider focus ring, arrow keys inside a slider, focus after Esc) are the recorded rules from round 4. f1 D-3 (Space reopens the menu) is the UI Automation artefact again.
    - f3 D-1 (Tab skips the YouTube list rows right after a link is added) is the case fixed in round 4 (focus restore); UI Automation still does not report that focus, so the evaluator could not see it. f3 D-2 (UI Automation calls that hung for 60 to 120 s while the process stayed responsive) was not diagnosed.
    - **f1 D-1 and f5 D-3 (provisional): at the end of the last episode with the playlist open, the controller and title bar are gone and Space, the arrows and P do nothing; closing the playlist brings the controller back.** I could not reproduce it: three runs of mine (sidebar open with focus in the list, a list row selected through UI Automation, natural end, 8 more seconds idle) kept the controller, caption pill and the end banner, and Space replayed. The popups are shown only while the main window is the active window (`IsActive`), and with five apps launching in turn the windows lose activation, which also kills posted keys; that is the likeliest cause, but it is not shown. Left open and unproven.
  - f4 found no major: loop 5 to 15 s verified by the timecode, clip saves keep `(2)`, lengths 15.12 s (copy, keyframes), 10.00 s (exact), 10.00 s (gif), a capture PNG saved; minor: quick menu and 보기 menu names differ, save banners with and without a folder, the exact-cut note stays, no key hint for Space, the arrows or M.
  - **Fixed after f2:** the range-mark banner now reads "구간 시작을 00:00:03에 표시했습니다. (지우기: Delete 키 · 보기 메뉴 > 구간 지우기)"; it still fits on one line (765 px popup, checked on a render of the banner window). Tests unchanged at 573.
  - **Incident (f2, disclosed):** in the native open dialog f2 clicked a file in the list instead of the open button, which opened one video from the user's own Videos folder in the QA app (its data folder was isolated). It was not captured and its name was not recorded; the app was closed at once and the step repeated. The earlier note about the dialog's "last location" still applies. After the round no stray files from the evaluators were left in `media-f*`, Pictures (top level) or Videos.
  - Tool note: right after launch `Process.MainWindowHandle` can point at a floating popup, so `Shot`, `Post-Key` and `Stop-Ieseo` go to the wrong window; the evaluators and I found the `Window`-class handle by hand.
- Method change: `Real-Shot` (screen capture of the window rectangle) was added to the harness and the brief; used from d2 on, only while the Windows session is unlocked.
- Process note: b2's first three launches ended at once with exit code 0. Most likely they ran without the harness data folder, which puts them under the installed app's single-instance name (`SingleInstance.Scoped`), so they would have handed their arguments to it; the installed app (PID 30328) was gone afterwards and b2 says it did not close it. This is inferred from the code and the report, not observed; whether a file reached the installed app is not known. d2 was told to start the app only through `Start-Ieseo`.
- Evaluators must not kill other Ieseo processes: the user's installed app (`%LOCALAPPDATA%\Programs\Ieseo`) was started at 02:19 and runs on the same desktop.

### Icons: the user's directive of 2026-12-17 ("use a popular open-source SVG icon set; a rounded feel")

- The app already bundled Google's Material Icons (the default, square-cornered variant) and the YouTube sheet had five hand-drawn line icons. The change keeps the set and its Apache-2.0 licence and switches to the official **Rounded** variant (`materialiconsround`, the same pinned revision `10ecc14…`), so there is one family everywhere.
- Done: 30 geometries replaced in place under the same keys; `Material.Delete` and `Material.Description` added; `Restore` (it is `filter_none`) now has a NOTICE entry (it had none); NOTICE regenerated with the new URLs and the SHA-256 of the downloaded files; the sheet's `YtLine.*` icons replaced by `Material.Close/Add/Description/Delete/PlayArrow` through `local:MaterialIcon`; README updated. The camera icon now has its lens centre (the old copy had dropped the SVG `<circle>`).
- Checks run: Release build 0 warnings, 0 errors; 575 tests pass (two new contract tests: every key is the Rounded variant with a NOTICE entry, sheets draw no hand-drawn paths; one test now lets the sheet take icon geometry, and only that, from the bundled set); an offscreen before/after render of all 32 icons; the real app with window-only captures: title bar, floating controller, quick menu, 보기 menu (check mark and chevrons), YouTube sheet with and without rows.
- Not done: no evaluator round has scored the new icons; sizes and stroke weights were not tuned (the Rounded glyphs are used as published).

### Code review of the branch (the user's "코드리뷰 실행 후 QA 실행", 2026-12-17)

- Run: `/code-review high origin/stable...HEAD` (63 commits, 94 files). It returned 10 findings; each was checked against the code before any change.
- **Fixed and covered by a test** (4 of the new tests fail on the old code, shown by putting the old code back for one run): (1) 재생 on an ended title called `AutoNextOffer.Cancel()`, so a replay silently switched auto-next off for that title; it now calls `Withdraw()` like the seek paths. (3) 정확히 failed on a source with an odd side (`width not divisible by 2 (1919x1080)` reproduced with the real ffmpeg); the encode now rounds each side down to even, checked with the real ffmpeg on 1919x1080 (gives 1918x1080, exit 0) and 1920x1080 (unchanged). (4) the keyframe banner and the "close the sheet" step read the live sheet after ffmpeg ended; they now read the `ClipJob` taken at the start, and a result that arrives after another file was opened leaves the new file's sheet open. (5) a failed or timed-out run left a half-written file; `ClipSave.Run` now deletes it (the name was free before ffmpeg started). (6) `UniquePath` returned the original name after 998 copies and ffmpeg runs with `-y`; it now falls back to a GUID suffix. (8) a shortened UNC path lost its leading `\\`. 
- **Fixed, no test needed:** (7, partly) removed `YouTubeListSave.OpenSheetLabel` (no user anywhere) and `LoopRange.NeedsMarksHint` (only compared with its own literal); kept `UiCopy.RangeClearHeader` (the README label guard uses it) and `PlaybackSession.RunClipSave` (seven tests use it as the synchronous entry). (9) removed `.ai/reports/qa-harness/tools/watch-merge.sh` (a personal watcher with local paths).
- **Not changed, on purpose:** (2) a file opened on its own also auto-advances to the next file in its folder. That is the documented behaviour (README, "A local file opened on its own … takes 이전 화 / 다음 화 and auto next from the videos beside it") and was added because evaluators P1 and P2 called its absence a major defect. The risk the reviewer names is real (a Downloads folder of unrelated clips plays on after a 3 s cancel window); it is a product decision, not a code defect, and is put to the user. (10) the folder scan in `Open()` runs on the UI thread and reads one `FileInfo` per video; on a slow network share it can stall the open. Not measured, not changed: a fix needs an off-thread scan handed back to the session.

### QA run after the code review (build `fc4828f`, 2026-12-18)

- Question answered: do the review fixes work in the running app, and do the core features still work? It is a functional QA by one script on a real app (UIA, posted keys, window-only `PrintWindow`); it is **not** the five-person evaluation, and no score is claimed.
- Automatic: Release build 0 warnings, 0 errors; 581 unit tests pass; smoke engine PASS (libmpv found through `IESEO_LIBMPV_DIR`) and window PASS. Without that variable the smoke engine part prints SKIP.
- Real app, fixed build: **A** an ended title shows 다음 화 (3) and 취소; pressing 재생 during the countdown removes it and plays from 00:00:00; the second ending offers 다음 화 (3) again and E03 opens. The same steps on the build before the fix (`app-dev4`): the second ending shows no countdown and the title stays. **B** a 1919x1080 VP9 source saved as 정확히 gives h264 1918x1080 + aac, the banner says 저장됨, the sheet closes. **C** empty state, open from the command line, clock runs, Space pause/resume, ←/→ ±10 s, volume ↓/↑ and M mute, speed C/Z, V hides and shows the subtitle, I/O marks with L keeping playback inside the range for 9 s, 보기 menu (34 rows), quick menu (7 tiles), YouTube list sheet, capture (one PNG 1280x720, banner 1장 저장됨), stream-copy clip (banner names the keyframe length 00:00:15 against the chosen 00:00:10; ffprobe 15.7 s), F11 and Esc, close and reopen resumes at 00:00:23 with the resume notice, 주소로 열기 enables 열기 only for an http(s) address.
- Measurement slips of mine, re-measured, none was an app defect: C2 (I had paused the video in the step before), C5 (the percentage text only shows on hover; I read the slider value instead), C7 (I read at a time without a cue). A UIA `SetValue` on the seek slider moved keyboard focus so that → and ← did nothing until the app restarted; that is a harness effect, but whether a real mouse drag on the slider leaves the keys dead (the earlier e1 D-1) was **not** tried here.
- Not covered: the five-person evaluation, real mouse, hover and drag, high DPI, HDR, 연결 장치로 재생, YouTube playback and download (network), webp and gif clips, multi-frame capture, the playlist sidebar and 이전/다음 buttons in this run.

### UI design pass (the user's "ui design 검토 및 재귀적 자기 개선 실행", 2026-12-29 to 12-30)

- Two rounds of review and repair of the whole interface, checked on Windows runners with pictures at 100 % and 150 %. What ran, the results and the open findings with their places in the code are in `.ai/reports/2026-12-30-ui-design-pass.md`. The two P1 findings of that list (a subtitle file of any name, 요약 says before the long work that there is no AI) were taken on 2026-12-30, followed by the bar that hides in fullscreen and the P2 list; the report says finding by finding what is done.

## NOT VERIFIED (running)

- Real mouse, hover, wheel and drag-and-drop behaviour; the capture and clip banners as pictures (not in the window capture).
- P4's own report file was not preserved (its sandbox refused the write; findings are quoted in this file).
- Speech-to-text, long videos, GPU differences.
