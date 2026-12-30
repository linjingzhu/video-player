using System.IO;
using System.Reflection;
using VideoPlayer.Core.Shell;

namespace VideoPlayer.Smoke;

/// <summary>Subtitle files a person brings: does a real drag onto the playing picture arrive, and does the player show what is in the file.</summary>
internal static partial class ScreenProbe
{
    private static async Task SubtitleOfAnyName()
    {
        var video = Path.Combine(_media, "기타", "긴 영상.mp4");
        var folder = Directory.CreateTempSubdirectory("ieseo-subtitles-").FullName;
        var file = Path.Combine(folder, "받은 자막 최종 수정본.srt");
        File.WriteAllText(file, "1\n00:00:00,000 --> 01:00:00,000\n다른 폴더에서 가져온 자막\n");
        var broken = Path.Combine(folder, "자막이 아닌 파일.srt");
        File.WriteAllBytes(broken, [0, 1, 2, 3, 0xff, 0xfe, 0, 9]);

        Open(video);
        await Wait(1500);
        await Pointer(0.5, 0.5);
        Click("SubtitlesMenu_Click");
        await Shot("67-subtitle-sheet-none");
        Expect(Find("NoSubtitlesText").IsVisible && Find("OpenSubtitleFileButton").IsVisible, "the subtitle sheet of a video without subtitles does not say so, or offers no way to open one");
        Key(0x1B);
        await Wait(300);
        Click("QuickMenuButton");
        await Wait(400);
        Press(QuickButton("SubtitleLanguageTile"));
        await Shot("67-quick-subtitles-none");
        Key(0x1B);
        await Wait(300);

        // The picture is a window of its own inside the player, and the drop has to find its way out of it.
        await DropOnThePicture(file);
        await Shot("68-subtitle-dropped", 900);
        Expect(_session.Shell.Subtitles.PrimaryPath == file && Mpv("sub-text") == "다른 폴더에서 가져온 자막",
            $"a subtitle file dropped on the picture: chosen '{_session.Shell.Subtitles.PrimaryPath}', the player shows '{Mpv("sub-text")}', the notice says '{_session.Shell.ClipBanner.Text}'");
        Expect(_session.Shell.ClipBanner.Text.Contains(Path.GetFileName(file), StringComparison.Ordinal), $"the notice after the drop says '{_session.Shell.ClipBanner.Text}'");
        Click("SubtitlesMenu_Click");
        await Shot("68-subtitle-sheet-added");
        RequireChosen("PrimarySubtitleRows", "주 자막 · 받은 자막 최종 수정본.srt, 선택됨");
        Key(0x1B);
        await Wait(300);

        // Saved in another program and back in the player.
        _window.GetType().GetField("_editedSubtitle", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(_window, ((string, DateTime)?)(file, File.GetLastWriteTimeUtc(file)));
        var editor = new System.Windows.Window { Width = 200, Height = 120, Left = 0, Top = 0, ShowInTaskbar = false };
        editor.Show();
        await Wait(400);
        File.WriteAllText(file, "1\n00:00:00,000 --> 01:00:00,000\n메모장에서 고친 자막\n");
        File.SetLastWriteTimeUtc(file, DateTime.UtcNow.AddSeconds(5));
        editor.Close();
        _window.Activate();
        await Shot("68-subtitle-edited", 900);
        Expect(Mpv("sub-text") == "메모장에서 고친 자막" && _session.Shell.ClipBanner.Text == UiCopy.SubtitleReloaded,
            $"an edited subtitle: the player shows '{Mpv("sub-text")}', the notice says '{_session.Shell.ClipBanner.Text}'");

        // What the player cannot read changes nothing and does not stay in the list.
        Open(broken);
        await Shot("68-subtitle-unreadable");
        Expect(_session.Shell.Status.Text == UiCopy.SubtitleUnreadable && _session.Shell.Subtitles.PrimaryPath == file
            && _session.Shell.Subtitles.AvailablePaths.Count == 1 && Mpv("sub-text") == "메모장에서 고친 자막",
            $"a file that is no subtitle: '{_session.Shell.Status.Text}', chosen '{_session.Shell.Subtitles.PrimaryPath}' of {_session.Shell.Subtitles.AvailablePaths.Count}, the player shows '{Mpv("sub-text")}'");

        // A video and its subtitle together, and both names strange to each other. Here the player steps through its decoders and loads the video again.
        Call("OpenPaths", (IEnumerable<string>)[file, Path.Combine(_media, "기타", "세로 영상.mp4")]);
        await Wait(2500);
        Expect(_session.Shell.Subtitles.PrimaryPath == file && Mpv("sub-text") == "메모장에서 고친 자막",
            $"a video and a subtitle dropped together: chosen '{_session.Shell.Subtitles.PrimaryPath}', the player shows '{Mpv("sub-text")}'");
        Directory.Delete(folder, recursive: true);
    }

    // As from the Explorer: another window has the keyboard, the button goes down there and up over the picture. DoDragDrop comes back only
    // after the button is up, so another thread moves the pointer.
    private static async Task DropOnThePicture(params string[] files)
    {
        var work = System.Windows.SystemParameters.WorkArea;
        var explorer = new System.Windows.Window
        {
            Width = 160, Height = 90, Left = work.Right - 170, Top = work.Bottom - 100, Topmost = true, ShowInTaskbar = false, WindowStyle = System.Windows.WindowStyle.None
        };
        explorer.Show();
        await Wait(300);
        await PointerOn(explorer);
        var from = System.Windows.Forms.Cursor.Position;
        var picture = ((System.Windows.Forms.Integration.WindowsFormsHost)Find("PlayerHost")).Child;
        var to = picture.PointToScreen(new System.Drawing.Point(picture.Width / 2, picture.Height / 2));
        Native.mouse_event(2, 0, 0, 0, 0);
        var hand = Task.Run(async () =>
        {
            for (var step = 1; step <= 10; step++)
            {
                await Task.Delay(60);
                Native.SetCursorPos(from.X + ((to.X - from.X) * step / 10), from.Y + ((to.Y - from.Y) * step / 10));
            }

            await Task.Delay(200);
            Native.mouse_event(4, 0, 0, 0, 0);
        });
        System.Windows.DragDrop.DoDragDrop(explorer, new System.Windows.DataObject(System.Windows.DataFormats.FileDrop, files), System.Windows.DragDropEffects.Copy);
        await hand;
        explorer.Close();
        await Wait(300);
    }

    // What the player itself says, not what the window believes.
    private static string Mpv(string property)
    {
        var engine = Field("_engine")!;
        var handle = engine.GetType().GetField("_mpv", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(engine);
        var read = engine.GetType().Assembly.GetType("VideoPlayer.App.Playback.MpvNative", throwOnError: true)!.GetMethod("ReadString")!;
        return (string?)read.Invoke(null, [handle, property]) ?? "";
    }
}
