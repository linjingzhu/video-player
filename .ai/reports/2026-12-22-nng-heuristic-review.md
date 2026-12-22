# NN/g 10 usability heuristics · review, plan and result (branch `linjingzhu/nng-usability`)

Question this answers: scored against Nielsen Norman Group's 10 usability heuristics, where does the player fall short on the current build (`d363c90`), what plan brings every heuristic to a pass, and did the implemented plan reach it. The scorer is one AI agent driving the real app (UI Automation, posted keys, window capture); it is not a usability test with people.

## Checklist and pass mark

Each heuristic starts at 10. Each open finding takes off by NN/g severity: 4 catastrophe −4, 3 major −3, 2 minor −1.5, 1 cosmetic −0.5. **Pass: every heuristic ≥ 8 and no open severity 3 or 4.**

| # | Heuristic |
|---|---|
| H1 | Visibility of system status |
| H2 | Match between system and the real world |
| H3 | User control and freedom |
| H4 | Consistency and standards |
| H5 | Error prevention |
| H6 | Recognition rather than recall |
| H7 | Flexibility and efficiency of use |
| H8 | Aesthetic and minimalist design |
| H9 | Help users recognize, diagnose, and recover from errors |
| H10 | Help and documentation |

## Round 0 · current build, observed on the real app

Evidence: session `m1` in `%TEMP%\ieseo-qa\sessions\m1` (build `app-dev5` = `d363c90` + libmpv), test clips `Show.S01E01..03.mp4`.

| ID | H | Sev | Finding | Evidence |
|---|---|---|---|---|
| F1 | H6, H7 | 3 | With media open the 보기 menu (정지, 구간 저장, 요약, 유튜브 다운로드, HDR, 재생목록, 프로그램 종료 …) is reachable only by right-clicking the picture: the controller's 보기 button is hidden (#83) and nothing on screen says the menu exists. No keyboard route (Shift+F10 / Menu key do nothing). | UIA of the controller: no `HamburgerButton`; posted Shift+F10 opened no popup |
| F2 | H7 | 2 | No standard open shortcuts: Ctrl+O (파일 열기) and an address shortcut are not handled. | `MainWindow.xaml.cs` key switch |
| F3 | H1 | 2 | **V** (자막 표시) gives no feedback; between subtitle lines the user cannot tell whether it toggled. | posted V: no banner, no visible change |
| F4 | H4 | 2 | The link button is named "유튜브 주소 입력" while the same action is "주소로 열기" on the start tile, the dialog title and the menu, and it opens any http(s) address. | UIA `OpenUrlButton` |
| F5 | H4 | 2 | Fit modes have different names in two places: 퀵메뉴 > 화면 조정 "맞춤 (영상 전체)" vs 보기 > 화면 맞춤 "전체 보이게". | Dump-Menus of 화면 조정; menu XAML |
| F6 | H9 | 2 | 주소로 열기 with a typed address that is not http(s): 열기 is greyed out with no reason given. | `UrlBox`='abc' → `OpenButton` en=False, no message |
| F7 | H9 | 2 | Network failure says "재생 실패 · 연결할 수 없습니다." with no next step. | `StatusText` after `http://127.0.0.1:9/none.mp4` |
| F8 | H10 | 2 | No in-app list of shortcuts; keys are only discoverable one tooltip or menu row at a time. | no F1 / help row |
| F9 | H2 | 2 | Status text "SW 폴백" is developer jargon. | `UiCopy.SoftwareFallback` |

Observed working (no finding): play/pause, ←/→ by 10 s, ↑ volume, M mute (button name flips to 음소거 해제), X/C/Z speed with a badge, I/O marks with banners naming how to clear, L cycles 구간 반복 → 끔, Delete clears, P opens the list (in fullscreen P explains why not), F11/Esc fullscreen, auto-next E01 → E02 with the 다음 화 capsule, 퀵메뉴 seven tiles and their submenus, capture (file written, banner names the folder), 주소로 열기 validation, empty stage tiles with disabled transport, YouTube list sheet.

| H | Round 0 | Findings |
|---|---|---|
| H1 | 8.5 | F3 |
| H2 | 8.5 | F9 |
| H3 | 10 | — |
| H4 | 7 | F4, F5 |
| H5 | 10 | — |
| H6 | 7 | F1 |
| H7 | 5.5 | F1, F2 |
| H8 | 10 | — |
| H9 | 7 | F6, F7 |
| H10 | 8.5 | F8 |

**Round 0 result: fail** (H4, H6, H7, H9 under 8; F1 is severity 3).

## Plan v1

| Step | Fixes | Change |
|---|---|---|
| S1 | F1 | Shift+F10 and the Menu key open the 보기 menu at the centre of the picture (Windows standard for a context menu). The 퀵메뉴 tooltip says where the full menu is. |
| S2 | F2 | Ctrl+O 파일 열기, Ctrl+U 주소로 열기, shown in the menu shortcut column and tooltips. |
| S3 | F3 | V shows a banner: "자막을 표시합니다." / "자막을 숨겼습니다." |
| S4 | F4 | Link button named and tooltipped "주소로 열기 (Ctrl+U)". |
| S5 | F5 | Quick-menu fit rows start with the 보기 names: "전체 보이게 (영상 전체)", "짧은 면 맞춤 (비율 유지)", "채우기 (화면 가득)". |
| S6 | F6 | Dialog shows why 열기 is off: "http:// 또는 https:// 로 시작하는 주소만 열 수 있습니다." |
| S7 | F7 | Failure line adds the next step: "… 주소와 인터넷 연결을 확인한 뒤 다시 여세요." |

Projected v1: H1 10, H2 8.5, H4 10, H6 10, H7 10, H9 10, H10 8.5 → passes the numbers.

### Challenge of v1

- S1 alone fixes the keyboard route, but a mouse user who never right-clicks still has no visible sign of the menu; a tooltip is only seen on hover. F1 stays partly open (H6 severity 2 → 8.5, still a pass but weak). Also F8 is untouched: the new shortcuts make an unlisted-shortcut problem bigger.
- S7: a wording change to a status the README lists; keep it to the network case so other failure words stay.
- F9 is left: "SW 폴백" is pinned by README and four tests; it is a minor jargon issue.

## Plan v2 (adopted)

v1 plus:

| Step | Fixes | Change |
|---|---|---|
| S8 | F8, F1 | **F1** opens a 단축키 sheet (one list, the same words as the menus) and the 보기 menu gets a last-group row **단축키 보기 (F1)**. The sheet's footer says "전체 메뉴: 화면 우클릭 또는 Shift+F10". |
| S9 | F1 | The empty-stage hint line names the same: "동영상 파일을 여기에 놓아도 됩니다 · 화면 우클릭: 전체 메뉴". |
| S10 | F9 | "SW 폴백" → "소프트웨어 재생" (README line and tests updated with it). |

Projected v2: every heuristic ≥ 9.5, no open severity ≥ 3 → **pass**; implement.

## Findings added while checking features (round 0, same build)

| ID | H | Sev | Finding | Fixed by |
|---|---|---|---|---|
| F10 | H2 | 2 | The jump-seconds sheet says "기본 10 · 전역 · AppData" and "OSD ±10". | "기본 10초 · 모든 영상에 적용", "화면 표시 ±10" |
| F11 | H4 | 1 | Quick-menu tiles and playlist rows draw the dotted system focus instead of the product focus rectangle. | `PlayerKeyboardFocus` on both styles |
| F12 | H1 | 2 | While a YouTube address loads, the window title is mpv's placeholder `watch?v=…` for about 15 s; the README says 불러오는 중…. | `YouTubeTitle.IsResolved` rejects the URL's last segment |
| F13 | H1 | 2 | Moving through the playlist with the arrow keys removes the only sign of which title is playing. | Play mark and bold title on the playing row |
| F14 | H4 | 2 | Playlist rows with a remove button are announced as `System.Windows.Controls.ListBoxItem` (UI Automation name). | Every row is named by its title |

## Round 1 · after commit `df165a9`, observed on the real app

| H | Round 0 | Round 1 | Evidence after the change |
|---|---|---|---|
| H1 | 8.5 | 10 | V → "자막을 숨겼습니다." / "자막을 표시합니다."; title "불러오는 중…" until "Me at the zoo"; play mark stays on E01 with focus on E02 (`nng1-side3.png`) |
| H2 | 8.5 | 10 | jump sheet reads "기본 10초 · 모든 영상에 적용", "화면 표시 ±10"; status word 소프트웨어 재생 |
| H3 | 10 | 10 | — |
| H4 | 7 | 9.5 | controller button named 주소로 열기; fit rows share names; white focus rectangle on tiles and rows (`nng1-qm2-win2.png`); rows named by title. Open: keyboard-focused playlist row shows its tooltip over the next row (sev 1) |
| H5 | 10 | 10 | — |
| H6 | 7 | 10 | Menu key opens the 34-row 보기 menu at the picture centre (`m3-menu-win1.png`); quick-menu tooltip and empty-stage hint name the route |
| H7 | 5.5 | 10 | Menu key, F1, Ctrl+O / Ctrl+U handled (Ctrl/Shift chords not observable through posted keys, see NOT VERIFIED) |
| H8 | 10 | 10 | — |
| H9 | 7 | 10 | 'abc' → "http:// 또는 https:// 로 시작하는 주소만 열 수 있습니다."; failure line names the next step |
| H10 | 8.5 | 10 | F1 sheet lists 18 shortcuts (`nng1-f1.png`) |

**Round 1 result: pass** (lowest H4 9.5, no open severity ≥ 2).

## Feature check (real app)

Working: open file (args, dialog tiles), auto-load SRT, play/pause, seek keys, volume, mute, speed, I/O/L/Delete with banners, rotate, fit and aspect submenus, fullscreen and Esc, P in fullscreen refused with a reason, playlist beside the window, auto-next E01 → E02, capture (file written), 구간 저장 원본복사 (file written, keyframe banner), 요약 HTML (page written without Ollama), 주소로 열기 validation and failure line, YouTube playback with title and download button, YouTube list sheet, jump-seconds / subtitle / clip sheets. Files the checks wrote to Pictures and Videos\구간 were deleted afterwards (only files newer than the check).

## NOT VERIFIED

- Menu key with focus in the floating chrome (caption pill) opens the menu and a later plain F10 does not (checked after review). Ctrl+O, Ctrl+U, Shift+F10 on the real app: posted key messages carry no Ctrl/Shift state; the same handler path was observed through the Menu key, and unit tests pin the wiring.
- YouTube download end to end: the save dialog could not be driven by UI Automation in this session. Two app instances (sessions m3, m4) ended without a crash log around a download attempt; a third (m5) stayed up for minutes with the dialog open. Cause not established; another session may share the harness folder.
- 연결 장치로 재생 (needs a wireless display), HDR, GPU fallback, speech-to-text model download, Ollama summary text.
- People: the scores come from one AI evaluator.

## Review

Independent reviewer agent (fresh context, given the requirements and the diff of `df165a9`): PASS, no findings. Its open risk, a stuck menu-key flag when the key release goes elsewhere, was closed in the follow-up commit (any other key clears the flag) and checked on the app as above. The reviewer did not build or run the app; the build, 708 tests and the runtime checks above were run by the manager.

## Round 2 · after the stable (#86) merge, rounded corners, scale follow and 항상 위

| Item | Result on the real app |
|---|---|
| H4 open sev 1 (focused playlist row tooltip over the next row) | Fixed: row tooltips show on hover only (`SetShowsToolTipOnKeyboardFocus(false)`); covered by a source test. The overlap itself was not re-captured. |
| 항상 위 restored from settings | `alwaysOnTop: true` → main and playlist windows topmost at start |
| Folder dialog with 항상 위 | 폴더 열기 dialog owned by the player and topmost (all five Windows Forms dialogs now get the player as owner) |
| #86 thumbnails with the playing mark | Rows 99 px with pictures; playing row named "재생 중 · Show.S01E02.mp4", bold with the play mark (`merge-check2/m2-win3.png`) |

No new finding of severity ≥ 2; every heuristic stays ≥ 9.5. **Round 2 result: pass.** The scorer is still one AI agent.
