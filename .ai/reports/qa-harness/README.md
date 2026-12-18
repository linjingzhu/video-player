# QA harness for the simulated-user evaluation

Answers: how were the five simulated-user scores in `.ai/ROADMAP.md` produced, and how can the run be repeated?
Scores come from AI agents playing personas, not from people.

- `BRIEF.md` - rubric (A function 30, B visibility 15, C operability 15, D consistency 15, E usability 15, F keep-using 10) and rules (no source reading, evidence for every claim).
- `tools/qa.ps1` - session-isolated driver (UI Automation, window capture, posted keys). Set `QA_SESSION` and, for a non-default build, `QA_APP` before dot-sourcing.
- `tools/realmouse.ps1` - `Window-At x y` and `Real-Click x y` for what posted messages cannot reach (a popup window of the app): moves the real cursor, clicks, puts the cursor back, and refuses unless the window under the point belongs to the app under test. Dot-source it after `qa.ps1`. Used by the author only; it takes over the mouse for a moment, so it is not for evaluators running beside a person.
- Copy these to `%TEMP%\ieseo-qa\` and add `app\` (a build with libmpv, ffmpeg, yt-dlp) and `media\Show.S01E01..03.mp4` (40 s test clips) to run it. The media files are not stored here.
- Limits: the Windows session must be unlocked for screenshots of overlays; real mouse, hover, wheel and drag-and-drop are not possible.
