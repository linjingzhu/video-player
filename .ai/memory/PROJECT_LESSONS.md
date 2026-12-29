---
doc_id: ai-project-lessons
version: 1.0.0
canonical_path: .ai/memory/PROJECT_LESSONS.md
updated: 2026-12-30
---

# Project Lessons

## Policy adoption baseline

- Evidence: linjingzhu/video-player at commit 88511907dae97ebc69e4ef5833565e904032b4af; shared source commit 94e808cc78d8ca194a8e20272a395551be3066db (ai-dev-rule 3.0.0).
- The repository default branch is stable; derive future work from this configured base rather than assuming main.
- GitHub Actions were removed in the 2026-09-25 policy adoption, then restored on 2026-11-22 for Windows CI (`.github/workflows/ci.yml`) and release packaging (`.github/workflows/release.yml`). Do not remove those workflows without a new instruction. A green workflow answers "did every step exit zero", not "playback works".
- A successful .NET build does not verify libmpv playback, device projection, GPU/HDR handling or the Windows shell. `tests/VideoPlayer.Smoke` checks that libmpv loads with `vo=null`, that small clips open, end and repeat and that a second sound track can be chosen, in software decoding without picture or sound (`PlaybackProbe.cs`), that `gpu-next` draws in a window (`PictureProbe.cs`, on a runner with the CPU and an SDR screen), and that the main window can be constructed and closed. A SKIP from that probe is an environment limit, not a playback pass.
- `UseWPF` removes the implicit `System.IO` global using (`Microsoft.NET.Sdk.WindowsDesktop` WPF props, `Using Remove="System.IO"`). Evidence: `dotnet build VideoPlayer.sln -c Release -p:EnableWindowsTargeting=true` at `474eb43` failed in `tests/VideoPlayer.Smoke/Program.cs` with CS0103 on `Path` and `File`. A WPF project must import `System.IO` itself. The same failure happens on Windows.
- Policy structure is separate evidence from application compilation, tests and runtime behavior. Do not report unrun application checks as successful.

## Preserved project memory

No prior repository entry instructions were present at the recorded baseline. No historical implementation lessons are invented here.

Only add future lessons with a concrete file, test, error or measured observation as evidence.

## Native runtime pins (2026-11-22)

- Evidence: PE import tables of shinchiro `mpv-dev-x86_64-20261111-git-bcde6b93cc` `libmpv-2.dll` and `ffmpeg-x86_64-git-cd4e96eb3` `ffmpeg.exe`. Both list `vulkan-1.dll` in the regular import directory, and the delay-import directory is empty. `scripts/package-release.ps1` therefore also downloads LunarG Vulkan Runtime 1.4.321.0 `vulkan-1.dll` (zip sha256 `f8ba79303face4b72a2f302f1a46e8c918995b54fbf24c0c9fc6c3d3ef525dca`). Archive checksums: libmpv `273c079b11ea5575822f972756f4c9a71149a5c10130353abeb8586738938452`, ffmpeg `b943ccb7b7760fd5d2c449ebcbedaac5ce85b64437a9d877af0761ba402ed118`.
- The dev archive contains one `libmpv-2.dll`. The ffmpeg archive contains one `ffmpeg.exe`. Clip export needs the `libwebp` encoder and a `gif` muxer; the package script runs `ffmpeg.exe -encoders` and `-formats` and fails the build when either is missing.

## Interface and background work (2026-12-30)

- The interface can be seen without a Windows PC: `gh workflow run ci.yml --ref <branch>` starts the real app, and the artifacts `screens` (100 %) and `screens-150` hold 96 pictures each and `log.txt`. The jobs fail only for cut-off popups, caught errors, doubled announcements, a clock that stands still and the few behaviours they press through. "0 problems" does not say that a screen looks right: run 52636580952 was green while the right line of a focus ring was cut off in `71-series-small`. Look at the pictures of what was changed.
- A run of ffmpeg holds three threads of the .NET pool and takes every core. On four cores the pool then grew by a thread only after about ten seconds, so a wait of 1.2 seconds came 10 to 23 seconds late and 40 of 53 clip saves took 23 to 37 seconds (run 52476489869). With `ToolProcess.MakeRoom` all 95 took 13 to 15 (run 52636613857). It looked like a flaky test before it was measured.
- In a loop that repeats a step of the tour, the first Esc after the start did not arrive on any runner (run 52636613857). Probably the Alt key the tour taps to come to the front; not proven. Whole tours are not affected.
