using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using VideoPlayer.App.Playback;
using VideoPlayer.Core.Playback;

namespace VideoPlayer.Smoke;

/// <summary>
/// Plays a clip into a real window with the app's video settings and looks at what reached the screen.
/// It answers "does gpu-next start and draw, in both HDR settings". A runner draws with the CPU on an SDR screen,
/// so it says nothing about a real graphics card, HDR output or how good the picture looks.
/// </summary>
internal static class PictureProbe
{
    public static (int Code, string Text) Run(string clip)
    {
        using var form = new Form
        {
            FormBorderStyle = FormBorderStyle.None,
            StartPosition = FormStartPosition.Manual,
            Bounds = new Rectangle(0, 0, 640, 480),
            TopMost = true,
            BackColor = Color.Black
        };
        using var engine = new MpvMediaEngine();
        engine.Host.Dock = DockStyle.Fill;
        form.Controls.Add(engine.Host);
        form.Show();

        var opened = engine.Open(clip, preferHardware: true);
        if (!opened.Success)
        {
            return (1, $"the clip did not open ({opened.Status})");
        }

        var colors = new List<int>();
        foreach (var mode in new[] { HdrMode.Auto, HdrMode.Off })
        {
            engine.SetHdrMode(mode);
            engine.Seek(0.4);
            engine.Play();
            colors.Add(WaitForPicture(form, engine));
        }

        var output = engine.VideoOutput;
        if (string.IsNullOrEmpty(output))
        {
            return (2, "no video output started; this machine has no usable Direct3D 11");
        }

        var detail = $"output={output} colors auto={colors[0]} off={colors[1]} hardware={engine.HardwareActive}";
        return output != "gpu-next" ? (1, "gpu-next did not start: " + detail)
            : colors.Min() < 8 ? (1, "the window stayed blank: " + detail)
            : (0, detail);
    }

    // The clip is a colour chart, so a drawn picture has many colours and an empty window one.
    private static int WaitForPicture(Form form, MpvMediaEngine engine)
    {
        var most = 0;
        var clock = Stopwatch.StartNew();
        while (clock.Elapsed < TimeSpan.FromSeconds(6) && most < 8)
        {
            for (var i = 0; i < 10; i++)
            {
                Application.DoEvents();
                engine.Pump();
                Thread.Sleep(20);
            }

            using var shot = new Bitmap(form.Width, form.Height);
            using (var graphics = Graphics.FromImage(shot))
            {
                graphics.CopyFromScreen(form.Location, Point.Empty, shot.Size);
            }

            var seen = new HashSet<int>();
            for (var x = 4; x < shot.Width; x += 16)
            {
                for (var y = 4; y < shot.Height; y += 16)
                {
                    seen.Add(shot.GetPixel(x, y).ToArgb() & 0xE0E0E0);
                }
            }

            most = Math.Max(most, seen.Count);
        }

        return most;
    }
}
