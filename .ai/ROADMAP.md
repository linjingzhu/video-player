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
- State: approved
- Evidence: `OA-1` is `open` and says no run was created. Runs `49270782947` (PR #65, Release) and `49271025100` (push to `stable`, CI) completed with success on 2026-12-14.
- Outcome: the ledger no longer tells the next run that CI cannot run.
- Acceptance: the row cites those runs. Closing the row is the owner's call and is left to them. A persistent report is written because a ledger row changes.
- Size S · Risk LOW

## R-4 · Confirm the CI-built release zip has `yt-dlp.exe` beside `Ieseo.exe`
- State: approved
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

## R-8 · YouTube link list sheet and automatic next playback
- State: approved
- Outcome: the user pastes several YouTube links (or one playlist link) into one sheet, they become the saved list, and playback moves on to the next video in the list when one ends.
- Evidence: the user's request on 2026-12-15. `YouTubeListStore` already keeps up to 200 items and persists them; there is no multi-link paste and README says automatic next is file-only for YouTube.
- Acceptance: tests show (a) link extraction keeps YouTube links only, de-duplicates by video id, keeps playlist links, (b) with a fake engine the next list item opens when the current one ends and the run stops after the last, (c) a single `v=` URL still plays alone. README rule for YouTube automatic next is updated. Answers "does the logic behave"; does not answer real network playback or how the sheet looks.
- Size M · Risk MEDIUM (changes a README product rule; resume and completion marking)

## R-9 · Text export from subtitles
- State: approved, after R-8
- Outcome: from the list sheet, each video can be saved as a `.txt` made from its manual subtitles, else its automatic subtitles in the original language.
- Evidence: the user's request; the logic exists and is tested in yt2txt (`tests/test_subtitles.py`, `tests/test_output.py`, `tests/test_batch.py`). The release zip already ships `yt-dlp.exe`.
- Acceptance: ported tests pass (subtitle choice, rolling-caption de-duplication, `{id}_{title}.txt` naming, first line source label, optional `[hh:mm:ss]`); a job queue runs at most 3 subtitle fetches at once; a fake yt-dlp process covers success, no subtitles, private, members-only, age-restricted, region-blocked; no cookies or login options appear in any command. Answers "does the code do what yt2txt does with fake inputs"; does not answer real YouTube.
- Size M · Risk MEDIUM

## R-10 · Speech-to-text when a video has no subtitles
- State: approved, spike first
- Outcome: a video without usable subtitles is transcribed on this machine and saved the same way.
- Evidence: the user's request; yt2txt does this with `faster-whisper large-v3-turbo`, CUDA `float16` or CPU `int8`, one transcription at a time.
- Acceptance: (1) spike: pick an engine that runs inside the .NET app (candidate: Whisper.net on whisper.cpp), record package size, model size, and speed and accuracy on one sample on this machine, compare with the faster-whisper numbers if it can be run; the decision is written here before integration; (2) integration behind an interface with a fake for tests; model downloaded on first use to a cache folder with a pinned SHA-256 and never inside the release zip; transcription is one at a time and does not start during playback unless the user allows it. Answers "does it transcribe the sample"; does not answer other languages, GPUs, or long videos.
- Size L · Risk HIGH (new native dependency, large download, GPU contention with libmpv)

## Challenge result (adversarial-reviewer, selection only)

Roadmap holds up; nothing dropped. R-1..R-4 evidence verified against the repository and CI. Findings applied above: R-1 how-to and SKIP caveat, R-2 extra sites and a weak test, R-4 partly covered by the package script, R-6 held. R-1 (Smoke project only) and R-2 (`src/VideoPlayer.App/*.cs` only) do not write the same files; R-5 before R-6 is right because both touch `App.xaml`.

## Run order

R-1 done on branch. Approved and run in this order: R-2, R-8, R-9, R-10, then R-3, R-4. R-5, R-6, R-7 wait for the user. Merging is never part of a run (`protected`).

## NOT VERIFIED (running)

- Whether the shared menu opens from the quick-menu button, the hamburger button and a stage right-click, and whether recent-file, chapter and checked-state items match in a running app.
- libmpv playback, GPU and HDR behaviour, the Windows shell, device projection.
