namespace VideoPlayer.Tests;

// Answers: do text subtitles clear the floating controller? (P1, e1: while paused the controller covered the lower part of the
// subtitle line.) Where they land on screen is checked on the running app with a real-screen capture; this pins the setting.
public class SubtitleLiftTests
{
    [Fact]
    public void Subtitles_are_lifted_above_the_floating_controller()
    {
        var engine = RepoSources.Read(Path.Combine("src", "VideoPlayer.App", "Playback", "MpvMediaEngine.cs"));
        Assert.Contains("MpvNative.Option(_mpv, \"sub-margin-y\", SubtitleMarginY);", engine, StringComparison.Ordinal);
        // The default is 22; the controller is 66 DIP tall and sits 16 DIP above the bottom edge, so the lift must be well above it.
        var at = engine.IndexOf("SubtitleMarginY = \"", StringComparison.Ordinal);
        Assert.True(at > 0);
        var digits = new string(engine[(at + "SubtitleMarginY = \"".Length)..].TakeWhile(char.IsDigit).ToArray());
        Assert.True(int.Parse(digits) >= 60);
    }
}
