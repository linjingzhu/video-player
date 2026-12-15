# Auto-dev roadmap

State card for the auto-dev loop. Read this first after a context reset.
Started by the user on 2026-12-14. Base: `stable` at `3e64178`. Working branch: `linjingzhu/auto-dev-roadmap`.
Verification: `dotnet build src/VideoPlayer.App/VideoPlayer.App.csproj -c Release`,
`dotnet test tests/VideoPlayer.Tests/VideoPlayer.Tests.csproj`,
`dotnet run --project tests/VideoPlayer.Smoke -c Release`.
`repository_mode: protected`: merging to `stable` needs the user's explicit instruction, and `merge_deploys: yes` means a visible change is shown before it merges.
The repository root `roadmap.md` is the user's own checklist (N-01..N-05); R-1..R-7 below map onto it.

States: `proposed · approved · in progress · merged · dropped`.

## R-1 · Runtime check that the two chrome menus are distinct, complete instances
- State: done on branch, merge pending (protected: needs the user's explicit instruction). Verified: build 0 warnings/0 errors, 400/400 tests, smoke window=PASS with the shared menu; negative check (x:Shared removed) gave window=FAIL "share one context menu instance"; XAML restored.
- Outcome: a broken or shared-instance context menu fails a check instead of reaching a user.
- Evidence: PR #65 moved the quick-menu and hamburger menus to one `x:Shared="False"` resource; its Verification section lists opening the menus in a running app as not run. Existing tests only read the XAML text.
- Acceptance: the smoke window child fails when `QuickMenuButton.ContextMenu` and `HamburgerButton.ContextMenu` are null, are the same object, or differ in item count or item order. Answers "does the real window build two equal menus". Does not answer whether a click opens them or whether dynamic items fill in.
- How (from the challenge): the Smoke project cannot read the internal `QuickMenuButton` and `HamburgerButton` fields (no `InternalsVisibleTo`), so it looks them up with `FindName`, at the `ApplicationIdle` close point in `tests/VideoPlayer.Smoke/Program.cs:242-255`. On a runner with no desktop that probe returns SKIP (`Program.cs:223`), so the check fails only where the window runs. CI run `49271025100` showed `window=PASS`, so it does run there.
- Size S · Risk LOW

## R-2 · One definition of the chrome-menu pair in code
- State: done on branch, merge pending. Verified: build 0 warnings/0 errors, 401/401 tests (new test fails if a second place names the pair), smoke window=PASS with R-1 check. Stage right-click still opens the quick-menu instance by design.
- Evidence: `new[] { QuickMenuButton.ContextMenu, HamburgerButton.ContextMenu }` appears at 7 sites in `ChapterMenu.cs`, `FitMenu.cs`, `LoopRangeMenu.cs`, `MainWindow.xaml.cs`, `RecentFilesMenu.cs`, `SpeedMenu.cs`, `YouTubeListMenu.cs`; `ShellMenuHooks.cs:47-48,52-53` and `MainWindow.xaml.cs:386,419` name the menus individually, outside the array.
- Outcome: adding a third chrome menu, or changing how the pair is found, touches one place.
- Acceptance: one accessor; no remaining literal of that array, and the individual sites above use it or are justified; build and 400 tests pass; R-1 still passes. `SeriesOnTokenTests.cs:220` only asserts the text `QuickMenuButton.ContextMenu` appears in the code and would pass after R-2 without checking it, so it is read and tightened rather than left as is.
- Depends on R-1. Size S · Risk LOW

## R-3 · Record in the owner ledger that Actions now run
- State: done on branch (OA-1 cites the runs; row left open for the owner)
- Evidence: `OA-1` is `open` and says no run was created. Runs `49270782947` (PR #65, Release) and `49271025100` (push to `stable`, CI) completed with success on 2026-12-14.
- Outcome: the ledger no longer tells the next run that CI cannot run.
- Acceptance: the row cites those runs. Closing the row is the owner's call and is left to them. A persistent report is written because a ledger row changes.
- Size S · Risk LOW

## R-4 · Confirm the CI-built release zip has `yt-dlp.exe` beside `Ieseo.exe`
- State: done (CI zip root lists Ieseo.exe, yt-dlp.exe, ffmpeg.exe, libmpv-2.dll side by side; artifact of run 49270782947)
- Evidence: `NOT VERIFIED` in `.ai/reports/2026-11-24-ytdlp-release-zip.md`. Release run `49270782947` built a zip on 2026-12-14.
- Outcome: the question that report left open is answered or stays listed.
- Acceptance: the zip artifact's file list shows the path of `yt-dlp.exe` relative to `Ieseo.exe`. Answers "is the file in the zip", not "does YouTube playback work". `scripts/package-release.ps1:320` already fails the build when the file is missing from staging; the zip listing adds the final layout. The `Ieseo-win-x64` artifact of that run is not expired (187 MB). If it expires first, the item stays `NOT VERIFIED` and says so.
- Size S · Risk LOW

## R-5 · Keyboard-focus visual policy for the remaining controls
- State: proposed, blocked on a product decision
- Evidence: `PlayerKeyboardFocus` (white outer and dark inner rectangle) is still the focus visual in 14 places in `App.xaml`, 7 in `SeriesPage.xaml` and 2 in `OpenUrlDialog.xaml`. Only the seek and volume sliders were changed to no focus visual, at the user's request.
- Outcome: one stated rule for which controls show a keyboard focus indicator.
- Acceptance: the user chooses between all removed, buttons keep one, or a different style; the choice is applied and tested; Tab order is still readable in a running app.
- Size M · Risk MEDIUM (keyboard accessibility)

## R-6 · UI design polish
- State: proposed, blocked on R-5 and on an interview with the user
- Evidence: the user asked for it on 2026-12-14 (`roadmap.md` N-05). No defect list exists yet because the app has not been run for a visual audit.
- Outcome: the screens read as one design under the product rules in `.ai/PROJECT_CONTEXT.md` § *Local rules*.
- Acceptance: a defect list from screenshots; the user approves the changes visually before any merge (`merge_deploys: yes`).
- Challenge: has no evidence yet; it is a placeholder for the interview, not ready work. Do not approve it together with R-5.
- Size M · Risk MEDIUM

## R-7 · Scenario scoring against the 90-point bar
- State: proposed, last
- Evidence: the user's original request for scenario-based evaluation to 90 or more.
- Outcome: a scored table the user can read, not a self-assessment.
- Acceptance: each score cites the observation it rests on; anything not observed is `NOT VERIFIED` and gets no score. libmpv is not present on this machine, so playback scenarios cannot be scored here.
- Size M · Risk LOW

## Merge with yt2txt (user decisions, 2026-12-15)

Transcription included; list auto-play on; entry is a sheet opened from the saved-YouTube menu; new sheets use yt2txt's design (light, `#007AFF`, rounded, line icons) and nothing else restyles. Recorded in `.ai/PROJECT_CONTEXT.md` § *Local rules*. Host is the C# player; the Python GUI, packaging and settings are not carried over. Source of the logic being ported: `linjingzhu/yt2txt` (`subtitles.py`, `output.py`, `links.py`, `media/youtube.py`, `transcribe.py`, `jobs/`).

## R-8a · YouTube link list: extraction and automatic next (logic)
- State: logic done on branch (416/416 tests, build 0 warnings; independent review: no Critical or Major, six Minor fixed). Merge pending. Sheet that calls it is R-8b.
- Outcome: pasted text becomes video ids in the saved list, and when one YouTube video ends the next list item plays on its own.
- Evidence: the user's request on 2026-12-15. `YouTubeListItem` holds ids only (`YouTubeListSave.cs:7`); a `list=` link is expanded with `yt-dlp --flat-playlist`; automatic next is gated to local files in `PlaybackSession.Chrome.cs:71`, `MediaSourceKind.cs` (`FileOnlyFeatures.Allows`) and `ApplyChromeMenus` (the 다음 화 자동 재생 item is disabled for URL sources). `OpenUrlTests.cs:190-205` asserts the opposite today.
- Decisions made here (reviewable): pasted links are appended to the saved list, de-duplicated by video id, capped at 200 (the existing `Add`); playlist links are expanded to ids by the existing process; the list is cleared only by an explicit action. The next video opens through `OpenUrl`, so it resumes at its saved position under the existing video-id resume key, and the last-10-seconds completion rule is unchanged.
- Acceptance: tests show (a) extraction keeps YouTube links only, de-duplicates by video id, passes playlist links to expansion, ignores other hosts; (b) with a fake engine the next list item opens after a natural end, nothing opens after the last item, nothing opens for a `v=` URL that is not in the list, and a cancel inside the 3 second window stops it; (c) local-file auto-next and series behaviour are unchanged; (d) `OpenUrlTests` is updated to the new rule and still asserts that an unlisted URL has no auto-next. README rule for YouTube automatic next is rewritten. Answers "does the logic behave with a fake engine"; does not answer real network playback or the sheet.
- Size M · Risk MEDIUM (changes a product rule; touches `PlaybackSession.Chrome.cs`, `FileOnlyFeatures`, `ApplyChromeMenus`)

## R-8b · YouTube list sheet (UI in the yt2txt design)
- State: code done on branch (426 tests, build 0 warnings, smoke builds the sheet; independent review: no Critical, one Major — titles shown as ids — fixed by background title lookup, minors fixed). Needs the user's look at `.ai/reports/shots/youtube-list-sheet.png` and a run in the app before merge.
- Outcome: a sheet opened from the saved-YouTube menu with a link box, a count, the list, and play per row.
- Evidence: the user's decisions of 2026-12-15 (sheet entry; yt2txt design on new screens only), recorded in `.ai/PROJECT_CONTEXT.md`. yt2txt's window has the link box, per-row status list and summary (`gui_window.py`).
- Acceptance: the sheet is built from its own `ResourceDictionary` (brushes `#F5F5F7`, `#007AFF`, hairline `#E5E5EA`, rounded corners) and line-icon geometry kept as `StaticResource`, not inline `Path Data` and not in `App.xaml` (`IconAndGaugeContractTests.cs:98-103` fails inline data; `SkinATokenTests.cs:137-165` guards the lime and lime-ban rules in the main files). Markup tests check the new files only use the new dictionary; the smoke window opens the sheet and closes it. The user sees a screenshot before any merge (`merge_deploys: yes`). Answers "does it build and follow the token tests"; looks and keyboard use are checked in a running app and, if not run, listed as NOT VERIFIED.
- Size M · Risk MEDIUM

## R-9 · Text export from subtitles
- State: code done on branch (471 tests, build 0 warnings; independent review: one Major — user yt-dlp config could add cookies, fixed with --ignore-config on the new commands — and minors fixed). Real yt-dlp and real YouTube not run (no yt-dlp on this machine). Not applied: the older playlist expansion and YouTubeDownload commands still read the user config.
- Outcome: from the list sheet each video can be saved as a `.txt` made from its manual subtitles, else its automatic subtitles in the original language.
- Evidence: the user's request; the logic is tested in yt2txt (`tests/test_subtitles.py`, `test_output.py`, `test_batch.py`). `yt2txt` reads subtitles through the yt-dlp Python API (`extract_info`, `ydl.dl(..., subtitle=True)`), which a process call cannot do; `SubtitleParser.cs` has only SRT and SMI and caps at 2 MB and 5000 cues, so it is not reused.
- Method: `yt-dlp.exe -J --no-playlist` to read the info JSON; `--skip-download --write-subs/--write-auto-subs --sub-langs --sub-format` to fetch; a process interface that returns exit code, stdout and stderr (the `IYouTubeTextProcess` shape) so the private, members-only, age, region errors can be mapped as in `korean_ytdlp_error`. Pure logic ported to C#: `subtitle_choices`, `match_language_key`, rolling-caption de-duplication (`cues_to_lines`), `build_filename`, `render_document`, VTT and json3 parsing. Export works per video id through `WatchUrl`.
- Acceptance: ported tests pass; at most 3 fetches run at once; a fake process covers success, no subtitles, private, members-only, age-restricted, region-blocked, malformed output; no cookie, login, header or range option appears in any command. Answers "does the code do what yt2txt does with fake inputs"; does not answer real YouTube.
- Size M · Risk MEDIUM

## R-10a · Speech-to-text spike
- State: done — see `.ai/reports/2026-12-15-whisper-spike.md` (base: real-time factor 0.16 on CPU, one Korean slip; turbo q5: 2.1–2.5 on CPU; GPU not verified)
- Outcome: a written decision on which engine can transcribe inside the .NET app, with measured numbers.
- Evidence: the user's request; yt2txt uses `faster-whisper large-v3-turbo`, CUDA `float16` or CPU `int8`, one transcription at a time.
- Acceptance: on this machine, with CPU only if no GPU is usable, one sample (made with the Windows speech synthesizer if no recording exists) is transcribed by the candidate engine (Whisper.net on whisper.cpp first); the note records package size, model size, load time, real-time factor and whether the text is right. How the native runtime would be pinned by SHA-256 and kept out of git is stated, and that audio extraction reuses the shipped `ffmpeg.exe`. If the faster-whisper numbers cannot be run here, the comparison is `NOT VERIFIED`. Answers "does it work on this sample here"; does not answer other languages, GPUs, long videos or playback contention.
- Size M · Risk MEDIUM

## R-10b · Speech-to-text integration
- State: proposed, needs a separate approval after R-10a
- Outcome: a video without usable subtitles is transcribed on this machine and saved the same way.
- Acceptance (draft): behind an interface with a fake for tests; model downloaded on first use to a cache folder with a pinned SHA-256, never inside the release zip; native runtime pinned in `scripts/package-release.ps1` and the zip layout in `.ai/PROJECT_CONTEXT.md` § *Release packaging* updated; one transcription at a time; a user setting, default off, for transcribing while a video plays.
- Size L · Risk HIGH (new native dependency, large download, GPU contention with libmpv)

## Challenge result (adversarial-reviewer, selection only)

Roadmap holds up; nothing dropped. R-1..R-4 evidence verified against the repository and CI. Findings applied above: R-1 how-to and SKIP caveat, R-2 extra sites and a weak test, R-4 partly covered by the package script, R-6 held. R-1 (Smoke project only) and R-2 (`src/VideoPlayer.App/*.cs` only) do not write the same files; R-5 before R-6 is right because both touch `App.xaml`.

Second challenge (R-8..R-10, adversarial-reviewer, verdict FAIL, all findings demonstrated in code): R-8 mixed replace and append semantics, did not name the auto-next gates (`Chrome.cs:71`, `FileOnlyFeatures`, `ApplyChromeMenus`, `OpenUrlTests.cs:190-205`) and was three items, so it is split into R-8a and R-8b; R-9 assumed the yt-dlp Python API, so the method is now `-J` plus `--write-subs` through a process that returns stdout and stderr, and `SubtitleParser.cs` is not reused; R-10 hid a setting, had integration approved with the spike, and ignored the pinned-binary rule, so it is split into R-10a (approved) and R-10b (needs its own approval); new sheets must keep icons as `StaticResource` geometry and their brushes out of `App.xaml`. Not demonstrated by the reviewer: `batch.py` concurrency, `transcribe.py`, `links.py`, Whisper.net size.

## Run order

R-1 and R-2 are done on branch. Approved and run in this order: R-8a, R-8b, R-9, R-10a, then R-3, R-4. R-10b needs its own approval after the spike. R-5, R-6, R-7 wait for the user. Merging is never part of a run (`protected`).

## NOT VERIFIED (running)

- Whether the shared menu opens from the quick-menu button, the hamburger button and a stage right-click, and whether recent-file, chapter and checked-state items match in a running app.
- libmpv playback, GPU and HDR behaviour, the Windows shell, device projection.
