# UI design pass: what was done and what is still open (branch `linjingzhu/ui-design-pass`, 2026-12-29 to 12-30)

Question this answers: after two rounds of review and repair of the whole interface, what is better, how was it checked, and which findings are still waiting. The reviewers were AI agents reading the code and looking at pictures of the real app on Windows runners; they are not people, and no score is claimed.

## What ran

- Round 1: eight audits (control bar, menus, playlist, sheets, YouTube window, accessibility, look, wording), then repairs. Round 2: a fresh look, a first-time user, keyboard and screen reader, and code reviews, then repairs until the user asked to close the run. The findings of round 2 that were not reached are listed below.
- New CI jobs `screens` (100 %) and `screens-150` (150 %): the real app is started on Windows, clicked through with a real mouse and keyboard, and photographed. They fail on cut-off popups, caught errors, doubled announcements and a clock that stands still.

## Checks on the final state

- Build, 1135 of 1135 unit tests and the smoke run on Windows; the picture tour at 100 % and 150 % with 96 pictures each and no problem (run 52636580952 on `ba0a423`; the commits after it change the end of one focus ring and documents).
- Independent code review of the last part (`42847a0..ba0a423`): no defect found. Not reached by it: the changes of names in `FitModes`, `MenuOrder`, `ShortcutGuide` and `UiCopy`, and the changed unit tests; skimmed only: `MainWindow.ToolTips.cs` and the newer tour steps. The parts before were reviewed by three reviewers, and what they found was repaired.
- Saving a clip on a runner with four cores, repeated: before `ToolProcess.MakeRoom` 40 of 53 rounds took 23 to 37 seconds, because a wait of 1.2 seconds came 10 to 23 seconds late; afterwards all 95 took 13 to 15 seconds.

## Open findings

Checked in the code before they were written down. P1 stops a task, P2 costs time or trust, P3 is polish.

### Subtitles

- **P1** A subtitle with another name than the video cannot be used: a dropped `.srt`/`.smi` is refused as `미지원 · SRT`, and the sheet and the quick menu only offer files named like the video (`SubtitleLocator.cs`, `PlaybackSession.Drop`; `AttachUserSubtitle` exists and only tests call it). Wanted: a dropped or chosen file becomes the 주 자막 at once, and a row `자막 파일 열기` in the sheet and in 퀵메뉴 > 자막 언어. Check first whether the rule "only the video's own folder" is the owner's.
  - Status 2026-12-31 (code at `f5faa85`): done (#104).
- **P2** 자막 편집 opens Notepad, but the saved change never appears: reload the track (`sub-reload`) when the window comes back and the file has changed.
  - Status 2026-12-31 (code at `f5faa85`): done (#104). Not checked with Notepad on a real PC.
- **P3** The text for an empty list should say why (`영상과 이름이 같은 자막 파일이 없습니다.`). The chosen row has an outline that looks like the focus ring (`MainWindow.Subtitles.cs`).
  - Status 2026-12-31 (code at `f5faa85`): done (#104).

### 요약, YouTube, 다운로드

- **P1** 요약 says only after the 465 MB download and the speech recognition that this PC has no Ollama (`VideoSummaryJob.cs`: transcript first, model afterwards). Look for the model first and say it in the question; `SummaryCopy.OllamaOff` should say install, and name the model to get.
  - Status 2026-12-31 (code at `f5faa85`): done (#104). The question before the long work names the model.
- **P2** The YouTube list calls links `저장된 영상`, which reads like downloaded files (`YouTubeListSave.EmptyLabel`, `YouTubeListSheet`): `목록에 있는 영상`; the playing row has no mark there. 구간 저장 on YouTube says `파일 영상에서만` instead of pointing to 구간 다운로드. Missing parts in 요약 and failed downloads give no next step (`SummaryCopy.NoFfmpeg`, `WhisperMissing`, `ModelDownloadFailed`, `YouTubeDownload.Failed`).
  - Status 2026-12-31 (code at `f5faa85`): done: list wording and the mark of the playing row (#109), the 구간 저장 reason (#109), next steps for missing parts and failed downloads (#104).
- **P2** 이전 화/다음 화 give a wrong reason (`첫 번째 영상`, `마지막 영상`) for a plain address and for a YouTube video that is not in the list (`MenuReasons.cs`).
  - Status 2026-12-31 (code at `f5faa85`): done (#109).
- **P3** One word for one thing: 다운로드 (not 내려받기, 받는 중), 이 PC (not 이 컴퓨터). `youtu.be/…` without `https://` is refused by 주소로 열기 but accepted by the list. `시작할 때 목록 열기` stands among the videos of the submenu without a divider. The YouTube window has other measures than the dialogs. `YouTubeListSheet.xaml` has a `MaxHeight` that can lose the last line at 100 %.
  - Status 2026-12-31 (code at `f5faa85`): done: one word (#104); address without `https://`, divider, window measures and the cut last line (#110).

### Capture and 구간 저장

- **P2** A capture run that reaches the end says only `20장 중 12장`, without reason, folder or 폴더 열기. 구간 저장 and then 취소 leaves marks the viewer never set, and L repeats that part. `저장할 수 없습니다.` gives no reason and no next step. The app writes `Videos / All files`, `Pictures` and `Videos\구간` in English.
  - Status 2026-12-31 (code at `f5faa85`): done (#109): reason and folder, marks of 구간 저장, save failures, folder names.
- **P3** `원본복사`, `핑퐁`, `정확히를`; a length that differs by one second from its two times; the question for 60 pictures hides the number; the folder rows of the two sheets differ; the number in 이동 간격 is boxed; − and + look active at their limits.
  - Status 2026-12-31 (code at `f5faa85`): done (#110).

### Start page and next title

- **P2** The start page does not offer the video of yesterday, although the place is stored: one quiet row `이어보기 · …`.
  - Status 2026-12-31 (code at `f5faa85`): done (#109).
- **P2** At rest 취소 of the countdown does not look like a button (`BorderBrush="Transparent"`).
  - Status 2026-12-31 (code at `f5faa85`): done (#109).
- **P3** `다음 화 (4)` reads as episode 4 (`4초 뒤 다음 화`, and 영상 for YouTube); `다음 화 >` uses a typed arrow; the start page says 동영상 where everything else says 영상.
  - Status 2026-12-31 (code at `f5faa85`): done: countdown words and arrow (#109), 영상 on the start page (#104).

### Keyboard and screen reader

- **P2** Inside a sheet ↑/↓ change the volume instead of moving between its rows. After Alt+Tab or a dialog the keyboard is no longer in the playlist or sheet it was in. Opening a sheet is not read out, and nothing says that Tab leads into it. The focus of a slider cannot be seen at value 0. Enter in 구간 저장 with nothing to save says nothing. On the folder page the text for an empty folder is not read out and Esc does not go back.
  - Status 2026-12-31 (code at `f5faa85`): done (#109). What Narrator or NVDA say is not checked.
- **P3** Held Space, Enter, F11, M, T, P, L, V, I, O and R act again and again.
  - Status 2026-12-31 (code at `f5faa85`): done (#109).

### Look

- **P2** A playlist that lies over the picture (maximized, or the normal window at 150 %) hides the countdown, its 취소 and open sheets. The empty part of the gauges is too dark (`SeriesOnTrackRestBrush` 2.0 to 2.2:1; `#747479` gives about 3:1).
  - Status 2026-12-31 (code at `f5faa85`): done (#109). The countdown, sheets and notices stand beside the playlist when they fit; wider ones can still lie under it.
- **P3** Notices break inside a word (`StatusText`, `ClipBannerText`, `CaptureBannerText`: `WholeWordsLine` is there and used by the questions). The heading `최근 / 시리즈` stands over an empty playlist. Square pictures beside round placeholders in the thumbnail view, and its × moves by 8 px. The scroll thumb shrinks to a dot in a long list. The playlist icon is grey beside white ones. The focus ring of the controller buttons is cut at the bottom, and focused buttons in sheets grow by 2 px.
  - Status 2026-12-31 (code at `f5faa85`): done: notices (#109); heading, thumbnails, ×, scroll thumb, list icon, focus ring and sheet buttons (#110).

### Not explained

- The clock of the window stood still twice in all runs (six seconds, and more than four while a clip was saved and the thread pool was full). The tour watches for it.
  - Status 2026-12-31 (code at `f5faa85`): **open**. #109 added a record of the longest waits; a stall at the first open was later measured in CI (`roadmap.md`, R-6).

## For the owner to decide

- The bar in fullscreen never hides; hiding it after three seconds would give back 78 px at 150 %.
- The YouTube window is dark since #80, while `PROJECT_CONTEXT.md` and `ROADMAP.md` record a light one. Recommended: keep it dark and correct the record.

## NOT VERIFIED

- On a real PC: graphics decoding, HDR, colours, sound, real YouTube and Ollama runs, the 음성 menu, closing during jobs, a wireless display, monitors with different scales, 125 % and 175 %, the acrylic glass.
- A real Korean keyboard in 한글 mode (the tour makes that key event by hand), and what Narrator or NVDA really say.
