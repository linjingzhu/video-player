using System.IO;
using VideoPlayer.Core.Shell;

namespace VideoPlayer.Smoke;

// Fullscreen: the picture has the whole screen, and the bar lies over it only while somebody wants it.
internal static partial class ScreenProbe
{
    private static async Task FullscreenBar()
    {
        Open(Path.Combine(_media, "기타", "긴 영상.mp4"));
        await Wait(1500);
        Click("Fullscreen_Click");
        await Wait(400);
        await Pointer(0.5, 0.45);
        await Shot("50-fullscreen", 300);
        var bar = Find("TransportBar");
        var screen = Find("PlayerRoot");
        var picture = Find("VideoHostBorder");
        RequireDrawn("TransportBar");
        Expect(Math.Abs(bar.ActualWidth - screen.ActualWidth) < 1 && Math.Abs(picture.ActualHeight - screen.ActualHeight) < 1,
            $"in fullscreen the bar is {bar.ActualWidth:0} wide and the picture {picture.ActualHeight:0} high, the screen is {screen.ActualWidth:0}x{screen.ActualHeight:0}");

        await Wait(3700);
        Expect(!bar.IsVisible, "in fullscreen the bar is still there after the mouse rested for 3 seconds");
        await Shot("50-fullscreen-at-rest", 0);

        var at = System.Windows.Forms.Cursor.Position;
        Native.SetCursorPos(at.X + 4, at.Y);
        await Wait(500);
        Expect(bar.IsVisible, "in fullscreen a move of the mouse does not bring the bar back");

        await Wait(3700);
        Key(0x20);
        await Wait(3700);
        Expect(_session.Shell.IsPaused && bar.IsVisible, $"in fullscreen: paused {_session.Shell.IsPaused}, the bar over the paused picture shows {bar.IsVisible}");
        Key(0x20);
        await Wait(3700);
        Expect(!_session.Shell.IsPaused && !bar.IsVisible, $"in fullscreen: playing on {!_session.Shell.IsPaused}, the bar shows {bar.IsVisible}");

        // Tab wakes the bar, and it stays while the keyboard is in it, through the change to the small controller too.
        Key(0x09);
        await Wait(3700);
        Expect(bar.IsVisible && bar.IsKeyboardFocusWithin, $"in fullscreen Tab does not go to the bar: it shows {bar.IsVisible}, the keyboard is on {KeyboardAt()}");
        await Shot("50-fullscreen-by-keyboard", 0);
        Key(0x7A);
        await Wait(900);
        Expect(_session.Shell.Screen == ShellScreen.Main && bar.IsKeyboardFocusWithin && bar.ActualWidth < 600,
            $"F11 with the keyboard in the bar: {_session.Shell.Screen}, a bar of {bar.ActualWidth:0}, the keyboard on {KeyboardAt()}");
        Key(0x1B);
        await Wait(300);
    }
}
