using System.Diagnostics;
using System.IO;
using VideoPlayer.App.Playback;
using VideoPlayer.Core.Playback;

namespace VideoPlayer.Smoke;

/// <summary>
/// Plays the small clips in samples/ through the app's own engine and session, without a picture or sound.
/// It answers "does this open, move and end", in software decoding. It says nothing about the GPU, HDR, or how the picture looks.
/// </summary>
internal static class PlaybackProbe
{
    /// <summary>Returns what went wrong, one line each; empty when everything played.</summary>
    public static IReadOnlyList<string> Run(string samples)
    {
        var problems = new List<string>();
        var work = Directory.CreateTempSubdirectory("ieseo-playback-").FullName;
        try
        {
            foreach (var (file, codec) in new[] { ("h264_aac.mp4", "h264"), ("vp9_opus.webm", "vp9"), ("wmv2_wmav2.wmv", "wmv2"), ("div3_mp3.avi", "msmpeg4v3"), ("mpeg2_mp2.mkv", "mpeg2video"), ("mjpeg_pcm.avi", "mjpeg"), ("h263_aac.mov", "h263") })
            {
                Play(Path.Combine(samples, file), codec, repeat: false);
            }

            // mpv reads $$ in a command string as $; the name has to reach it untouched.
            var odd = Path.Combine(work, "값 $$ ${x} 'q'.mp4");
            File.Copy(Path.Combine(samples, "h264_aac.mp4"), odd);
            Play(odd, "h264", repeat: false);

            // Cut in the middle: it stops before the length the file claims.
            var whole = File.ReadAllBytes(Path.Combine(samples, "h264_aac.mp4"));
            var cut = Path.Combine(work, "cut.mp4");
            File.WriteAllBytes(cut, whole[..(whole.Length * 7 / 10)]);
            Play(cut, "h264", repeat: false);
            Play(cut, "h264", repeat: true);
            ChooseSound();
        }
        finally
        {
            try
            {
                Directory.Delete(work, recursive: true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
            }
        }

        return problems;

        // two_audio.mkv: English AAC (the default) and Korean AC-3.
        void ChooseSound()
        {
            using var engine = new MpvMediaEngine(headless: true);
            var session = new PlaybackSession(engine, Directory.CreateDirectory(Path.Combine(work, "sound")).FullName) { AutoNext = false };
            var two = Path.Combine(samples, "two_audio.mkv");
            Expect("first open", two, 2, 1, "aac");
            if (!session.SelectAudioTrack(2))
            {
                problems.Add("two_audio.mkv: the second sound track was refused");
            }

            Settle(session);
            Check("after choosing", 2, 2, "ac3");
            Expect("a video with one track", Path.Combine(samples, "h264_aac.mp4"), 1, 1, "aac");
            Expect("the next video, same language", two, 2, 2, "ac3");

            void Expect(string step, string path, int tracks, int selected, string codec)
            {
                session.Open(path);
                Settle(session);
                Check(step, tracks, selected, codec);
            }

            void Check(string step, int tracks, int selected, string codec)
            {
                if (session.AudioTracks.Count != tracks || session.SelectedAudioTrack != selected || engine.AudioCodec != codec)
                {
                    problems.Add($"sound, {step}: {session.AudioTracks.Count} tracks, {session.SelectedAudioTrack} playing as {engine.AudioCodec}; expected {tracks}, {selected}, {codec}");
                }
            }
        }

        static void Settle(PlaybackSession session)
        {
            for (var i = 0; i < 10; i++)
            {
                Thread.Sleep(50);
                session.Tick(DateTimeOffset.UtcNow);
            }
        }

        void Play(string path, string codec, bool repeat)
        {
            var name = Path.GetFileName(path) + (repeat ? " (repeat)" : "");
            using var engine = new MpvMediaEngine(headless: true);
            var session = new PlaybackSession(engine, Directory.CreateDirectory(Path.Combine(work, Guid.NewGuid().ToString("N"))).FullName) { AutoNext = false };
            var opened = session.Open(path);
            if (!opened.Success)
            {
                problems.Add($"{name}: did not open ({opened.Status})");
                return;
            }

            if (repeat)
            {
                session.TogglePlaybackLoop();
            }

            var furthest = 0d;
            var restarts = 0;
            var clock = Stopwatch.StartNew();
            while (clock.Elapsed < TimeSpan.FromSeconds(10) && restarts < 2 && (repeat || !session.Shell.IsPaused || furthest == 0))
            {
                Thread.Sleep(50);
                session.Tick(DateTimeOffset.UtcNow);
                if (engine.Position < furthest - 0.3)
                {
                    restarts++;
                    furthest = 0;
                }

                furthest = Math.Max(furthest, engine.Position);
            }

            if (!string.Equals(engine.VideoCodec, codec, StringComparison.OrdinalIgnoreCase))
            {
                problems.Add($"{name}: video codec is {engine.VideoCodec}, expected {codec}");
            }

            if (repeat ? restarts < 2 : !session.Shell.IsPaused || furthest < 0.5)
            {
                problems.Add($"{name}: {(repeat ? "did not repeat" : "did not play to its end")} (at {engine.Position:0.00} of {engine.Duration:0.00}, furthest {furthest:0.00})");
            }
        }
    }
}
