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
- State: proposed
- Outcome: a broken or shared-instance context menu fails a check instead of reaching a user.
- Evidence: PR #65 moved the quick-menu and hamburger menus to one `x:Shared="False"` resource; its Verification section lists opening the menus in a running app as not run. Existing tests only read the XAML text.
- Acceptance: the smoke window child fails when `QuickMenuButton.ContextMenu` and `HamburgerButton.ContextMenu` are null, are the same object, or differ in item count or item order. Answers "does the real window build two equal menus". Does not answer whether a click opens them or whether dynamic items fill in.
- Size S · Risk LOW

## R-2 · One definition of the chrome-menu pair in code
- State: proposed
- Evidence: `new[] { QuickMenuButton.ContextMenu, HamburgerButton.ContextMenu }` appears at 7 sites in `ChapterMenu.cs`, `FitMenu.cs`, `LoopRangeMenu.cs`, `MainWindow.xaml.cs`, `RecentFilesMenu.cs`, `SpeedMenu.cs`, `YouTubeListMenu.cs`; `ShellMenuHooks.cs` names both menus separately at two more.
- Outcome: adding a third chrome menu, or changing how the pair is found, touches one place.
- Acceptance: one accessor; no remaining literal of that array; build and 400 tests pass; R-1 still passes. `SeriesOnTokenTests` asserts the string `QuickMenuButton.ContextMenu` exists in the code, so that test is read and kept meaningful.
- Depends on R-1. Size S · Risk LOW

## R-3 · Record in the owner ledger that Actions now run
- State: proposed
- Evidence: `OA-1` is `open` and says no run was created. Runs `49270782947` (PR #65, Release) and `49271025100` (push to `stable`, CI) completed with success on 2026-12-14.
- Outcome: the ledger no longer tells the next run that CI cannot run.
- Acceptance: the row cites those runs. Closing the row is the owner's call and is left to them. A persistent report is written because a ledger row changes.
- Size S · Risk LOW

## R-4 · Confirm the CI-built release zip has `yt-dlp.exe` beside `Ieseo.exe`
- State: proposed
- Evidence: `NOT VERIFIED` in `.ai/reports/2026-11-24-ytdlp-release-zip.md`. Release run `49270782947` built a zip on 2026-12-14.
- Outcome: the question that report left open is answered or stays listed.
- Acceptance: the zip artifact's file list shows the path of `yt-dlp.exe` relative to `Ieseo.exe`. Answers "is the file in the zip", not "does YouTube playback work". If the artifact has expired, the item stays `NOT VERIFIED` and says so.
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
- Size M · Risk MEDIUM

## R-7 · Scenario scoring against the 90-point bar
- State: proposed, last
- Evidence: the user's original request for scenario-based evaluation to 90 or more.
- Outcome: a scored table the user can read, not a self-assessment.
- Acceptance: each score cites the observation it rests on; anything not observed is `NOT VERIFIED` and gets no score. libmpv is not present on this machine, so playback scenarios cannot be scored here.
- Size M · Risk LOW

## Run order

R-1, R-2, R-3, R-4 can run unattended after approval. R-5, R-6, R-7 wait for the user.

## NOT VERIFIED (running)

- Whether the shared menu opens from the quick-menu button, the hamburger button and a stage right-click, and whether recent-file, chapter and checked-state items match in a running app.
- libmpv playback, GPU and HDR behaviour, the Windows shell, device projection.
