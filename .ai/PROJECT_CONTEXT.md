---
doc_id: ai-project-context
version: 1.0.0
canonical_path: .ai/PROJECT_CONTEXT.md
updated: 2026-11-24
---

# video-player Context

Repository: linjingzhu/video-player. Evidence baseline: 88511907dae97ebc69e4ef5833565e904032b4af.

## repository_mode

```text
repository_mode: protected
```

## Facts the checks read

```text
base_branch: stable
merge_deploys: yes
runtime_gate: none
test_command: dotnet test tests/VideoPlayer.Tests/VideoPlayer.Tests.csproj
lint_command: none
build_command: dotnet build src/VideoPlayer.App/VideoPlayer.App.csproj -c Release
generated: .NET bin/ and obj/ outputs from application source : dotnet build src/VideoPlayer.App/VideoPlayer.App.csproj -c Release
external_scripts: unverified; inspect the affected product surface before changing script loading
public_ids: unverified; no new public-identifier allowlist established by this policy update
owner_ledger: .ai/reports/OWNER_ACTIONS.md
```

`merge_deploys: yes` is a conservative assumption because external deployment integrations have not been verified. It does not assert that a deployment is configured. On 2026-11-22 the product request restored GitHub Actions: `.github/workflows/ci.yml` builds and tests on pull requests and pushes to `stable`, and `.github/workflows/release.yml` builds the downloadable zip. Do not remove those workflows without a new instruction. A value of `none` above means no applicable verified command was established, not a passed check.

## Authoritative product constraints

Windows desktop player 이어서 plays local files and plain HTTP(S) URLs using libmpv/FFmpeg, with a documented Korean shell, subtitle, resume and series experience.

No store, DRM, accounts, cookies or login. Casting uses the Windows wireless-display picker only; exclude custom receivers, DLNA, Chromecast and AirPlay. URL saving is a plain GET of the same URL without auth/cookies/headers/range or HLS key unwrapping. ProRes, DNxHD, camera RAW, encrypted WMV and DVD/ISO are excluded. Preserve all detailed README shell, subtitle, seek and resume rules.

## Current architecture

VideoPlayer.sln with src/VideoPlayer.App and tests/VideoPlayer.Tests. README specifies Windows application builds, libmpv-2.dll placement beside Ieseo.exe, D3D11VA/DXVA acceleration with software fallback, and the full UI contract.

`tests/VideoPlayer.Smoke` is a Windows console probe. It loads libmpv with `vo=null`, plays the clips in `samples/` through the real engine (software decoding, no picture or sound), draws one clip in a real window with `vo=gpu-next` and checks that colours reach the screen, and starts the real application long enough to construct and close the main window. It prints SKIP and exits 0 when the runner has no desktop, or when the window process faults in a way that indicates a missing GPU.

## Current development slice

Adopt the shared ai-dev-rule 3.0.0 policy and Codex/Claude capabilities and remove tracked GitHub Actions workflows. Application implementation and package/build configuration are unchanged. Later application work must consult current source, README and the retained project documentation rather than infer a feature roadmap from this maintenance slice.

The 2026-11-22 product request supersedes the workflow removal for `.github/workflows/ci.yml` and `.github/workflows/release.yml` only.

## Permanently excluded scope

Keep the product boundaries stated above and in the repository's product documents. Additional exclusions not established by those sources are unknown; this policy update creates no new product roadmap.

## Local rules

- SeriesOnPlayer is a visual UI reference only. Do not integrate Naver services: Naver accounts/login, SeriesOn catalog/store/purchases/rentals, service licenses or DRM, advertising, service-backed recommendations, Naver APIs/telemetry/updaters, or proprietary Naver playback/casting DLLs. Recreate the main player UI in WPF with the 이어서 identity and the existing libmpv playback path. This product boundary was explicitly confirmed on 2026-12-07.
- Gauges, slider tracks and fills must have square corners, without rounding. Remove all visible gauge handles, including clip endpoint handles; keep track dragging and keyboard input. UI action icons must use Google's official Material Design icons, bundled locally with their license; do not substitute hand-drawn paths, Unicode icon glyphs or third-party lookalikes. Confirmed on 2026-12-07.
- The main transport has no 지우기 button. Playlist and 보기 controls must use distinct icons. Remove 시리즈 entries from menus. The caption quick menu uses the supplied horizontal seven-action reference: 파일열기, 자막언어, 자막편집, 화면비율, 화면조정, 화면캡처, 환경설정. Implement with existing local playback features and no Naver service integration. Confirmed on 2026-12-07.
- The product merges the yt2txt tool (private repository linjingzhu/yt2txt) into the player: a YouTube link list that can be played in order with automatic next, and text export from subtitles with a speech-to-text fallback. Confirmed on 2026-12-15 (transcription included, list auto-play on, entry is a sheet opened from the saved-YouTube menu). The new YouTube-list and text-export sheet use yt2txt's design components: light macOS-style surfaces, system blue `#007AFF` accent, rounded corners, and its line-drawn icons. On those screens only, this replaces the Material-icon and lime-accent rules above. Every other screen keeps the rules above, and the gauge square-corner rule still applies to any gauge. Confirmed on 2026-12-15. **The colours were decided anew on 2026-12-30:** the window has been dark with the silver accent like every other window since #80, and the user chose to keep it so; the light surfaces and the blue accent no longer apply.
- A subtitle the viewer brings by hand (drop, 자막 파일 열기, 파일 열기) may have any name and lie in any folder of the PC; only the automatic lookup is limited to files named like the video beside it. It is not remembered for the next opening. 요약 looks for the summary AI before the long work and asks when there is none. The bar in fullscreen hides after three idle seconds, as it does in a window. The user approved these on 2026-12-30.
- "As wide as the video" means the application window, not the floating controller: in a window the player takes the picture's shape so no black bars stand beside it, and the floating controller stays compact (520px). This corrects #94, which had widened the controller. Confirmed by the user on 2026-12-26.
- Keyboard focus on a slider (seek, volume) is never a border: the user asked for the white focus border on the seek slider to be removed. A slider shows focus by lightening its track, the filled part most and never shorter than 4 px (so it shows at 0 as well), with no handle and square corners. Buttons and list rows keep the white outer and dark inner rectangle. Confirmed by the user earlier in the QA-to-90 run (2026-12-15); recorded here so a later pass does not add a border back.

## Repository guidance migration

No previous CLAUDE.md or AGENTS.md was present at the recorded base commit. The shared ai-dev-rule 3.0.0 documents govern generic development workflow, model routing, reporting and merge authority; they supersede contradictory older generic instructions. This does not relax repository-specific product, data or security boundaries. The current explicit user request authorizes this batch policy merge; protected is the safe default for future unrelated work.

A successful .NET build does not verify libmpv playback, device projection, GPU/HDR handling or the Windows shell. No automated full-runtime command was identified in README.

## Verification limits

Policy structural checks and whitespace checks validate the policy update only. Application dependencies, builds, runtime behavior, visual behavior, external deployments, generated-output completeness, external scripts and public identifiers were not fully verified during adoption. Commands above are grounded in tracked README, package/build configuration or prior guidance; they have not been claimed to pass here.

## Video summary (요약 HTML 만들기)

Confirmed by the user on 2026-12-21 (interview): one row in the 보기 menu after 캡처, progress in the clip banner with Esc to cancel, output in the capture folder, file and YouTube videos, speech recognition from the start. The summary AI is a local Ollama only (loopback address; a remote address is refused, and there is no Claude or other cloud option), so transcript, audio and images never leave the PC. The model and address come from `settings.json` keys `summaryModel` and `ollamaUrl` (no UI). The only hosts the summary code may name are `127.0.0.1`, `huggingface.co` (the pinned `ggml-small.bin`, downloaded after a yes/no question) and `www.youtube.com` (links); `SummaryWiringTests` pins that list. The page is one self-contained HTML file: CSP `default-src 'none'; img-src data:`, escaped text, no script. Timestamp links exist only for YouTube. whisper.cpp (b5907 CPU build) ships in the release zip under `whisper\`; the model does not. This is the speech-to-text fallback the yt2txt merge asked for, but only for 요약 HTML 만들기; the YouTube list's **텍스트로 저장** still reports a video without subtitles as such.

## Release packaging

`scripts/package-release.ps1` publishes a self-contained win-x64 Release build and downloads `libmpv-2.dll`, `ffmpeg.exe`, `vulkan-1.dll`, and official `yt-dlp.exe` 2026.12.12 and `deno.exe` 2.9.9 from pinned SHA-256 URLs, plus the whisper.cpp b5907 CPU build (`whisper-cli.exe`, `whisper.dll`, `ggml*.dll`) staged under `whisper\`. The zip places `yt-dlp.exe` and `deno.exe` beside `Ieseo.exe`. The zip is `artifacts/Ieseo-win-x64.zip`, or `artifacts/Ieseo-<tag>-win-x64.zip` when `-Version` is set. `.github/workflows/release.yml` runs that script and uploads the zip. Native binaries are not committed.

The zip also holds `uninstall.exe` (single-file build of `src/VideoPlayer.Uninstall`) and `uninstall-files.txt`, which the script writes as every staged file except the uninstaller. `uninstall.exe` deletes only the listed files, so it never removes other files in the folder the zip was unzipped into, and it keeps `%APPDATA%\VideoPlayer` unless the user answers yes. Confirmed on 2026-12-19: no installer (`setup.exe`) is built.

Confirmed by the user on 2026-12-21 (interview): a YouTube video shows a red YouTube mark in the title bar left of the title (the one drawn logo; every other icon stays Material Rounded) and a **download** button in the controller. With a marked I/O section the button downloads that section, otherwise the whole video. The two 보기 > 유튜브 rows stay. Downloads run off the UI thread with a save dialog, forced container, ffmpeg merge, partial-file cleanup and an audio-stream check; no cookies or login.

Requested by the user on 2026-12-22: a **스크린샷** button left of the download button. One JPG in a folder of its own under Downloads, named `영상이름-yyyy-MM-dd-HH-mm-ss`, and the same picture on the clipboard. It replaces the older rule that the transport has no camera, and unlike 캡처 it works for YouTube too.
