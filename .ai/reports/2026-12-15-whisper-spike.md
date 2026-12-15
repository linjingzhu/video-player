# R-10a · Speech-to-text spike (Whisper.net)

Question this answers: does Whisper.net (whisper.cpp) transcribe a short sample inside a .NET 8 process on this machine, and with what size, load time and speed. It does not answer other languages, real recordings, noise, long videos, GPU use, or playback running at the same time.

Run on 2026-12-15 in a scratch console project outside the repository (`%TEMP%\ieseo-whisper-spike`). Nothing from it is committed.

## Setup
- Machine: Windows 11, NVIDIA GeForce RTX 2080 Ti (11 GB). The run below is CPU only (see GPU note).
- Packages: `Whisper.net` 1.9.1, `Whisper.net.Runtime` 1.9.1 (CPU). Target net8.0.
- Samples: made with the Windows speech synthesizer, 16 kHz mono 16-bit WAV. Korean voice "Microsoft Heami", English voice "Microsoft Zira". About 10 seconds each. These are synthetic voices, not people.
- Language was set per sample (`ko`, `en`); automatic language detection was not measured.

## Numbers
| Model | File size | Load | Korean 10.8 s | English 9.9 s | Text |
|---|---|---|---|---|---|
| `ggml-base.bin` | 147,951,465 B (141 MB) | 0.28 s | 1.67 s, real-time factor 0.16 | 1.57 s, 0.16 | English exact. Korean exact except one phrase: "붙여 넣으면 차례대로" came out as "붙여넘은 차례대로". |
| `ggml-large-v3-turbo-q5_0.bin` | 547.4 MB | 0.64 s | 22.9 s, 2.12 | 24.7 s, 2.49 | Both exact. |

Real-time factor is processing time divided by audio length; below 1 is faster than real time. On CPU the base model would take about 1.6 minutes for a 10-minute video; the turbo q5 model about 21–25 minutes.

Package size: `Whisper.net` nupkg 0.80 MB, `Whisper.net.Runtime` nupkg 17.6 MB (all platforms). The Windows x64 native files that would ship are 1.97 MB (`whisper.dll`, `ggml-whisper.dll`, `ggml-base-whisper.dll`, `ggml-cpu-whisper.dll`).

Pinned hashes seen (SHA-256):
- `ggml-base.bin` `60ED5BC3DD14EEA856493D334349B405782DDCAF0028D4B5DF4088345FBA2EFE`
- `ggml-large-v3-turbo-q5_0.bin` `394221709CD5AD1F40C46E6031CA61BCE88931E6E088C188294C6D5A55FFA7E2`
- `whisper.net.1.9.1.nupkg` `B501CB8743E6C67B504CF194EC0BDBCAF21A1C0951A0F28CC82516D743BA1ECB`
- `whisper.net.runtime.1.9.1.nupkg` `B5224F0DAD44D5EB8233E5D83F4333A8A3FCCADC77095F50F361F06D65E0736B`
Models came from `https://huggingface.co/ggerganov/whisper.cpp/resolve/main/<file>`.

## GPU note
`Whisper.net.Runtime.Cuda.Windows` 1.9.1 was added. The run still used the CPU (no CUDA folder appeared next to the build, and the time got no better: 30.4 s and 32.0 s). `nvcc` and `CUDA_PATH` are absent on this machine, so the CUDA toolkit libraries it needs are missing. GPU speed is NOT VERIFIED.

## Reading
- Whisper.net runs inside the app on CPU with no Python. The native part is under 2 MB.
- The base model is fast and mostly right on clean synthetic speech, but made one Korean mistake. A smaller word error on clean TTS says little about real speech.
- The turbo model is accurate here but too slow on CPU for whole videos. It needs a working GPU runtime to be usable; that was not shown.
- yt2txt uses `large-v3-turbo` on a GPU with `float16`. This spike cannot compare against faster-whisper (not installed here): NOT VERIFIED.

## What R-10b would have to do (not decided)
- Keep binaries out of git. The native runtime comes from the pinned NuGet package version; the zip layout in `.ai/PROJECT_CONTEXT.md` § *Release packaging* would need the four DLLs added and `scripts/package-release.ps1` extended.
- Download the model on first use into a cache folder, verify the SHA-256 above, and never put it in the release zip (141 MB for base, 547 MB for turbo q5).
- Audio extraction would reuse the shipped `ffmpeg.exe` (`-ac 1 -ar 16000`). That command was not run in this spike.
- One transcription at a time. Transcribing while a video plays is a setting, default off, because libmpv and the model would compete for the CPU and GPU. Not measured.
- A default model choice (base for speed, turbo for quality) needs the user's call, and a real-speech sample.

## NOT VERIFIED
- Real human speech, noise, music, accents, other languages, automatic language detection.
- Any video longer than about 10 seconds; memory use; CPU use while libmpv plays.
- GPU (CUDA) speed; faster-whisper comparison.
- The `ffmpeg.exe` extraction command and the pinned-download script.
