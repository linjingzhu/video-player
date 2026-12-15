# video-player

Windows desktop **이어서**. Local files, plus hamburger **주소로 열기** for http(s) only. No store, DRM, accounts, cookies, or login.

SeriesOnPlayer is a visual reference only. Naver login, SeriesOn catalog/store/purchases/rentals, service DRM, advertising, service-backed recommendations, APIs, telemetry, updaters and proprietary Naver playback/casting libraries are excluded.

UI action icons use Google's official Material Icons, bundled as local vector geometry. The pinned source revision and Apache-2.0 license ship in `Assets/MaterialIcons.NOTICE.txt` and `Assets/MaterialIcons.LICENSE.txt`. Gauge tracks and fills have square corners and no visible handles, including clip endpoints. Click or drag anywhere on a gauge; focused gauges retain keyboard navigation.

The player, subtitle/series selections and auxiliary actions share the QuickTime-style silver accent (`#D1D1D6`) on graphite chrome. Primary buttons use dark text on silver; keyboard focus shows a white outer and dark inner rectangle on buttons and list rows, and on the seek and volume sliders the filled part of the track turns lighter while the slider has focus (no border and no handle on a slider, by the user's request). A focused menu row is grey, a checked one keeps its check mark and a light tint, so the two are not confused. The volume icon and its tooltip reflect muted, low and high volume, and the play tooltip follows the current play/pause action. Icon sizes stay 18px in the caption, 24px in the transport and 30px in the quick menu.

## Confirmed P0

- **Containers:** MP4, MKV, AVI, WMV, MOV, WebM
- **Video:** H.264, HEVC, VP8, VP9, AV1, MPEG-4 ASP
- **Audio:** AAC, AC-3, E-AC-3, MP3, FLAC, Opus, Vorbis, PCM
- **Subtitles:** SRT, SMI, embedded in MKV/MOV. Primary autoload prefers `stem.ko.srt`, then `stem.srt` / `stem.smi`. `.en.srt` is suggested for secondary and never auto-on. **퀵메뉴 > 자막언어** selects local or embedded primary/secondary tracks. **보기 > 자막** retains the subtitle sheet. **자막 표시** click toggles primary visibility only, including native embedded subtitles. Plain **V** uses the same toggle.
- **Decoder:** libmpv (FFmpeg). Media Foundation alone is not used
- **GPU:** D3D11VA, then DXVA, then software. libmpv file-loaded, end-file, and hwdec-current decide after open. An end-file error uses the existing failure slot. Hardware failure falls back to software, keeps playing, and uses that same slot.
- **HDR:** automatic pass-through when the display supports it (libmpv / D3D11). **보기** items **HDR 자동** / **HDR 끄기**. Default 자동. No HDR badge on the transport bar. No two-column settings panel
- **Cast:** hamburger / video right-click **보기** list. Idle item **연결 장치로 재생** opens the Windows wireless-display / ProjectionManager picker (Miracast / Play to). While projecting that item is **연결 끄기**. No DLNA, Chromecast, AirPlay, custom receiver, cookies, headers, or DRM. No cast badge, eject icon, or transport-bar button. Failure uses the dashed status slot (Korean one-liner) and does not crash. Local files and plain http(s) already in the player.
- **Out of scope:** ProRes, DNxHD, camera RAW, encrypted WMV, DVD/ISO
- **Playback:** speed 0.5–2.0x (resets to 1.0 on restart), last volume saved to AppData when it changes (debounced, and again on exit) and restored on launch, jump seconds 1–60 (default 10, same value forward/back), seek, wheel volume
- **Resume key:** local files are path + size. Plain http(s) sources use the exact URL string (no size). YouTube uses the 11-character video id. Last 10 seconds marks the current title **complete only** and does not seek the next episode
- **Open URL:** 퀵메뉴 / hamburger **주소로 열기** only. http and https, including a YouTube watch, youtu.be, shorts, m.youtube.com, or music.youtube.com/watch link. The dialog hint is **파일 주소 또는 유튜브 링크**, drawn in white (`#FFFFFF`) on the black field, including the typed address. YouTube streams through libmpv's ytdl hook (`ytdl=yes`, `script-opts=ytdl_hook-ytdl_path=...`, `ytdl-raw-options=no-playlist=`). The release zip places pinned `yt-dlp.exe` beside `Ieseo.exe`. The player still looks beside `Ieseo.exe`, then on PATH. If it is missing, playback does not start and the status slot says **yt-dlp 필요**. A ytdl load failure uses that same slot. No login, cookies, headers, or age-restricted bypass. A `list=` URL plays only the `v=` video. The window title is **이어서 —** the mpv `media-title`, or **불러오는 중…** until it arrives. The header label stays **이어서**. YouTube is not added to 최근 파일. While it plays, **캡처** and **구간 저장** stay visible but gray, including Ctrl+Shift+C. Invalid/empty/unparseable URLs disable **열기** and never call mpv. Playback/network failure uses the dashed status slot (no cookie/auth UI). Chapter skip only if the stream has chapters (no IntroDB, no invented URL markers). URL subtitles are embedded tracks plus a user-picked local file; no same-folder autoload; `.en` secondary suggest stays file-only. Series tree, capture, and clip-save stay file-only. 다음 화 auto-next is file-only too, with one exception: a YouTube video that is in the saved YouTube list (**저장된 유튜브**) opens the next item of that list at its natural end, with the same 3 second cancel window, and the 다음 화 / 이전 화 buttons step through that list. It stops after the last item, it does nothing for a YouTube video that is not in the list or when 다음 화 자동 재생 is off, and a failed open ends the countdown instead of retrying. The next video resumes at its saved position under the video-id resume key. Pasted links are added to the end of the saved list without duplicates (a playlist-only link is expanded with yt-dlp), up to 200 items. **저장된 유튜브 → 유튜브 목록 열기…** opens a sheet (light yt2txt look, only on that sheet) to paste links, play or remove a row, clear the list after a second press, and **텍스트로 저장**: each listed video's original-language subtitles (manual before automatic) are written as `{id}_{title}.txt` in a folder you pick, three videos at a time, with a source line (**출처: 수동 자막** or **출처: 자동 자막**). A video without subtitles is reported as such; there is no speech-to-text yet. The checkable item **시작할 때 목록 열기** in the same menu (off by default, saved in `settings.json` as `openYouTubeListAtStart`) opens this sheet when the app starts, unless the app was started to open files. **다른 이름으로 저장** is enabled only for the current plain http(s) source, not YouTube: OS save dialog, then a plain GET of that same URL (no cookies, headers, Range, auth, or HLS key unwrap). Failure uses the dashed banner and never prompts for credentials
- **Window:** remember size. Next launch is windowed. Open and drag-drop
- **jumpSeconds:** global AppData integer 1–60, default 10. Forward and back share one value. **보기 > 이동 간격(초)** accepts any integer in that range; **퀵메뉴 > 환경설정 > 이동 간격** offers 5 / 10 / 15 / 30 / 60-second presets. No skip-seconds control on the transport bar

## Confirmed P0 shell

- Caption: centered title **이어서** in silver `#D1D1D6` on solid `#2B2B2D`. The header stays **이어서**; the window title carries the current filename or YouTube title. Right: **퀵메뉴** and Windows minimize / maximize / fullscreen / close buttons. No visible **파일 | 보기** bar. The caption quick menu opens a horizontal seven-tile panel: **파일열기 / 자막언어 / 자막편집 / 화면비율 / 화면조정 / 화면캡처 / 환경설정**, with group dividers and a close button. It supports arrow keys and Escape; unavailable media actions are disabled.
- Quick actions use existing local playback features. **자막편집** opens the selected local subtitle in Notepad; embedded-only subtitles cannot be edited. **화면비율** offers original / 16:9 / 4:3. **화면조정** offers fit, fullscreen and HDR controls. **화면캡처** opens the existing capture controls in an owned window above native video. **환경설정** exposes auto-next, automatic skipping, jump seconds, fit and HDR. Broader file/URL and playback commands remain in **보기**. There is no **시리즈** menu entry.
- The **재생목록** panel is closed by default and opens on the right at **280px**, using the silver list button in the bottom bar. It shows the playing season’s episodes (or the standalone current source), plus resume and recent series. Double-click or Enter plays a selected entry. Selection and scroll remain stable between playback ticks. **파일 열기** and **폴더 열기** remain available in the panel footer.
- The empty stage uses a dark gray background with the big **파일 열기** button, two smaller buttons (**주소로 열기** and **유튜브 목록**, the same actions as the menu) and drag-and-drop guidance. Video uses remaining width. No large centered play icon. Click the video surface to toggle play/pause. Right-click on the video stage opens the existing **보기** command list at the cursor. Right-clicks on the transport bar and chrome menus are ignored.
- Transport: a full-width **56px** bar on solid `#262628`, with a seek track along its top edge. Left: rewind · play · **stop** · fast-forward, horizontal volume + numeric level, silver timecode, then **시작** / **끝** / **반복**. Right: file opener, playlist toggle with a playlist icon, and **보기** with a hamburger icon. The **지우기** button is removed. I/O ticks and the loop band remain without draggable endpoint handles. **시작** and **끝** (keys I and O) store the current position, show it on the bar (`시작 00:00:12`), and say so in a short banner. **Delete** or the menu item **구간 지우기** forgets both marks and the range repeat (a whole-file repeat stays); there is still no clear button on the bar. **반복** (key L) repeats the whole file, or the stored range once both marks exist. The same range still drives **구간 반복** and **구간 다운로드**. Skip ±N, **이동 간격(초)**, 자막 표시, HDR and device projection remain in the existing menus.
- Menu wording: the file commands are **파일 열기…**, **주소로 열기**, **폴더 열기**, **다른 이름으로 저장** and **프로그램 종료** (the bar's **끝** is the range end, never the quit command). Names are Korean words first: **자막 표시** (key V), **여기까지 건너뛰기**, **이동 간격(초)**, **전체 보이게** / **채우기** under **화면 맞춤**, speed items written **0.5x … 2.0x**. **구간 반복** keeps its name when no range is marked; it is disabled and its tooltip says to mark **시작**(I) and **끝**(O) first. `MenuLabelGuardTests` fails on a repeated menu header or a bare CC, I/O or URL. The 보기 menu is grouped by separators: open (with a **유튜브** submenu holding 저장된 유튜브, 유튜브 다운로드, 구간 다운로드, 영상 목록 저장), playback, view, subtitles and skipping, range and capture, HDR, and **프로그램 종료** last with no confirmation (the position is saved on exit). A disabled item prints what turns it on in the shortcut column and as a tooltip, for example **구간 반복** shows `시작·끝을 먼저 표시`. After a mouse click on a button of the main window (transport, caption bar, sidebar) keyboard focus returns to the player so the next **Space** plays or pauses instead of pressing that button again; pressing a button with Tab then Space/Enter keeps focus on it. Sheets and dialogs are not affected, and closing the quick menu returns focus to the player. The capture and clip save banners name the folder by its full path (the middle is shortened with … when it is long), and the keyframe-copy banner carries the path on a second line. Reopening a file at a saved position shows **이어서 재생 · 00:00:06부터** for four seconds; a speed other than 1.0x shows next to the time on the bar; a section title in the sidebar list (최근 / 시리즈) is smaller, muted and cannot be selected. After the mouse is released on the seek or volume slider focus also returns to the player, so the arrow keys skip by the 이동 간격 instead of nudging the slider.
- Keys, each named where its action is (tooltip or menu hint): **Space** play/pause, **←** / **→** step back/forward by the 이동 간격, **↑** / **↓** volume, **M** mute, **I** / **O** range start/end, **L** repeat, **Delete** clear the range, **R** rotate, **V** 자막 표시, **X** / **C** / **Z** slower / faster / normal speed, **Enter** or **F11** fullscreen, **P** opens the 재생목록 sidebar and puts focus in its list (**Esc** inside it closes it and returns focus to the player), **Esc** closes a sheet or leaves fullscreen, **Ctrl+Shift+C** capture. `KeyHintTests` fails when a handled key has no hint text or a hint names a key that is not handled.
- 구간 저장 (file videos only) has four formats. **원본복사** (default) copies the streams and can only cut at a keyframe, so the file may start earlier and run longer than the range; the banner then reports the written length and the chosen one. **정확히** re-encodes to an mp4 (h264 video, aac audio) that starts and ends where the range does, and takes longer. **webp** and **gif** are silent loops with the fps and ping-pong controls. The release script refuses an ffmpeg without the libx264 and aac encoders (and libwebp and the gif muxer).
- **다음 화** is an end-region video overlay, not a transport label
- Skip capsules (**인트로 / 리캡 / 크레딧 건너뛰기**) sit bottom-right on the video only and share the next-episode corner — one capsule when ranges do not overlap. Sources: locked chapter aliases and **보기 > 여기까지 건너뛰기** (season-folder key, shared). No marker hides the button. Default On is button only; **건너뛰기 자동** is a 3s cancel. Recap wins overlap. Credits CTA while in credits; next-episode CTA after credits end in the last 10s. No IntroDB
- Status bar is a dashed slot and **hidden when idle**. Failure line only: **미지원** / **SW 폴백** / **장치에 연결할 수 없습니다.** / **yt-dlp 필요** / **유튜브를 열 수 없습니다.** Loading text is not a status line.
- **Enter** and **F11** toggle fullscreen, as does video-stage double-click. Enter/Space activate focused buttons; Enter activates a focused playlist entry. The fullscreen transport floats above native video on `#262628` at 80% opacity, **16px** inset, radius **4**. The caption and playlist are hidden in fullscreen. Playing hides controls after 3 idle seconds; paused playback keeps them visible. Returning to windowed mode restores the full-width dock and previous playlist visibility.
- No always-on-top pin

## P1 series

- Drill-down: show → season → episode (folder = season)
- Columns: 회차 / 제목 / 진행. Sort by episode only. No explorer file table
- Auto next **ON** by default. Natural end waits 3 seconds (cancel) and shows an end-region **다음 화** CTA
- A local file opened on its own (file dialog, drag-drop, command line) takes **이전 화 / 다음 화** and auto next from the videos beside it in the same folder, in episode order, unless a series that already contains it is loaded. A folder with one video has no next. When a video ends with nothing to play next, the play button reads 재생 and pressing it plays from the start.
- The main player’s right-hand playlist reuses the existing series index; this page retains the show → season → episode drill-down.

## Build

```bash
dotnet test tests/VideoPlayer.Tests/VideoPlayer.Tests.csproj
# Windows:
dotnet build src/VideoPlayer.App/VideoPlayer.App.csproj -c Release
```

Place `libmpv-2.dll` beside `Ieseo.exe`. The shell still opens if it is missing. A local Windows build can fetch the pinned runtime with `scripts/package-release.ps1` (below) instead of copying the DLL by hand.

## Download

Tags named `v*` and a manual run of the **Release** workflow publish `Ieseo-<tag>-win-x64.zip` on the GitHub Release for that tag. Pull requests upload the same zip as a workflow artifact named `Ieseo-win-x64` and do not publish a release.

1. Download `Ieseo-<tag>-win-x64.zip` from the release (or from the workflow artifact).
2. Unzip it.
3. Run `Ieseo.exe`.

The zip is a self-contained 64-bit build for Windows 10 or later. It does not need a separate .NET install. Beside `Ieseo.exe` it contains `libmpv-2.dll`, `ffmpeg.exe` (webp and gif clip export), `vulkan-1.dll`, and `yt-dlp.exe` (official yt-dlp 2026.11.23). The pinned libmpv and ffmpeg binaries import `vulkan-1.dll` by name, so the loader is part of the zip. `THIRD-PARTY.txt` in the zip lists the source URL and SHA-256 of each download, including `yt-dlp.exe`. Those binaries are not committed to the repository.

Build the zip locally on Windows with PowerShell 7, the .NET 8 SDK, and 7-Zip:

```powershell
pwsh -File scripts/package-release.ps1
```

That writes `artifacts/Ieseo-win-x64.zip`. Pass `-Version v0.1.0` to name a release zip `artifacts/Ieseo-v0.1.0-win-x64.zip`. Publishing still happens only from the Release workflow, when a `v*` tag is pushed or the workflow is run manually with that tag.

## License

MIT
