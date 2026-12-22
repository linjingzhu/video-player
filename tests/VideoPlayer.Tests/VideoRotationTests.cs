using VideoPlayer.Core.Playback;
using VideoPlayer.Core.Shell;

namespace VideoPlayer.Tests;

public class VideoRotationTests
{
    [Theory]
    [InlineData(0, 90)]
    [InlineData(90, 180)]
    [InlineData(180, 270)]
    [InlineData(270, 0)]
    [InlineData(450, 180)]
    [InlineData(-90, 0)]
    public void Each_turn_is_ninety_degrees_clockwise(int current, int next)
        => Assert.Equal(next, VideoRotation.NextQuarter(current));

    [Fact]
    public void Quarter_turns_reach_the_engine_and_last_for_that_video()
    {
        using var workspace = new TempWorkspace();
        var engine = new FakeMediaEngine();
        var session = new PlaybackSession(engine, workspace.Data);
        Assert.Equal(0, session.RotationDegrees);
        Assert.Equal(0, engine.AppliedRotation);

        Assert.Equal(90, session.RotateQuarterTurn());
        Assert.Equal(180, session.RotateQuarterTurn());
        Assert.Equal(270, session.RotateQuarterTurn());
        Assert.Equal(0, session.RotateQuarterTurn());
        Assert.Equal(0, engine.AppliedRotation);

        var sideways = workspace.File("sideways.mp4", [1]);
        Assert.True(session.Open(sideways).Success);
        session.RotateQuarterTurn();
        Assert.True(session.Open(sideways).Success);
        Assert.Equal(90, session.RotationDegrees);
        Assert.Equal(90, engine.AppliedRotation);

        Assert.True(session.Open(workspace.File("upright.mp4", [1, 2])).Success);
        Assert.Equal(0, session.RotationDegrees);
        Assert.Equal(0, engine.AppliedRotation);
    }

    [Fact]
    public void Each_turn_says_the_new_angle()
    {
        using var workspace = new TempWorkspace();
        var session = new PlaybackSession(new FakeMediaEngine(), workspace.Data);
        session.RotateQuarterTurn();
        Assert.Equal(string.Format(UiCopy.RotationSet, 90), session.Shell.ClipBanner.Text);
        session.RotateQuarterTurn();
        session.RotateQuarterTurn();
        session.RotateQuarterTurn();
        Assert.Equal(UiCopy.RotationCleared, session.Shell.ClipBanner.Text);
    }

    [Fact]
    public void Rotate_is_on_the_r_key_and_both_menus()
    {
        var code = RepoSources.MainWindowCode();
        var xaml = RepoSources.Read(Path.Combine("src", "VideoPlayer.App", "MainWindow.xaml"));
        Assert.Contains("case Key.R when StageVolumeKeyAllowed()", code, StringComparison.Ordinal);
        Assert.Equal(1, Count(xaml, "Header=\"90도 회전\" InputGestureText=\"R\" Click=\"Rotate_Click\""));
    }

    private static int Count(string text, string value)
    {
        var count = 0;
        var index = 0;
        while ((index = text.IndexOf(value, index, StringComparison.Ordinal)) >= 0)
        {
            count++;
            index += value.Length;
        }

        return count;
    }
}
