using VideoPlayer.Core.Playback;
using VideoPlayer.Core.Shell;

namespace VideoPlayer.Tests;

public class FloatingTransportTests
{
    [Theory]
    [InlineData(1280, 720, 1920, 1080, FitModes.Contain, 1280)] // fills the stage
    [InlineData(1600, 720, 1920, 1080, FitModes.Contain, 1280)] // bars at the sides
    [InlineData(1280, 900, 1920, 1080, FitModes.Contain, 1280)] // bars above and below
    [InlineData(1280, 720, 1440, 1080, FitModes.Contain, 960)]  // 4:3
    [InlineData(1280, 720, 1080, 1920, FitModes.Contain, 520)]  // portrait: the buttons need more
    [InlineData(1280, 720, 1080, 1920, FitModes.Crop, 1280)]
    [InlineData(1280, 720, 1080, 1920, FitModes.Cover, 1280)]
    [InlineData(1280, 720, 0, 0, FitModes.Contain, 520)]        // size not known yet
    [InlineData(400, 300, 1920, 1080, FitModes.Contain, 400)]
    [InlineData(0, 0, 1920, 1080, FitModes.Contain, 0)]
    public void The_controller_is_as_wide_as_the_picture(double stageW, double stageH, double videoW, double videoH, string fit, double expected)
        => Assert.Equal(expected, FloatingTransport.Width(stageW, stageH, videoW, videoH, fit, 520), 3);

    /// <summary>The controller reaches the right corner now, where 다음 화 and a playlist floating over the picture used to have room.</summary>
    [Fact]
    public void What_sits_in_the_bottom_right_corner_stays_above_the_controller()
    {
        Assert.Equal(64, FloatingTransport.Reach(1));
        var overlay = RepoSources.Read(Path.Combine("src", "VideoPlayer.App", "MainWindow.Overlay.cs"));
        Assert.Contains("VideoOverlayStack.Margin = new Thickness(0, 0, NoticeGap, _transportInPopup ? (FloatingTransport.Reach(Ui) / Ui) + NoticeGap : NoticeGap);", overlay, StringComparison.Ordinal);
        var chrome = RepoSources.Read(Path.Combine("src", "VideoPlayer.App", "MainWindow.FloatingChrome.cs"));
        Assert.Contains("ActualHeight - FloatingTransport.Reach(Ui)", chrome, StringComparison.Ordinal);
        Assert.Contains("ActualHeight - inset * 2 - FloatingTransport.Reach(Ui)", chrome, StringComparison.Ordinal);
    }
}
