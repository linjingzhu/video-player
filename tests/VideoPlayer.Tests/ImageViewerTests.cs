using VideoPlayer.Core.Media;
using VideoPlayer.Core.Playback;

namespace VideoPlayer.Tests;

public sealed class ImageViewerTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "ieseo-images-" + Guid.NewGuid().ToString("N"));
    private readonly FakeMediaEngine _engine = new() { VideoCodec = "png", AudioCodec = null, FailHardware = true };

    public ImageViewerTests() => Directory.CreateDirectory(_folder);

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private string File_(string name)
    {
        var path = Path.Combine(_folder, name);
        File.WriteAllBytes(path, [1, 2, 3]);
        return path;
    }

    private PlaybackSession Session() => new(_engine, Path.Combine(_folder, "data"));

    [Theory]
    [InlineData("a.png")]
    [InlineData("a.JPG")]
    [InlineData("a.jpeg")]
    [InlineData("a.webp")]
    [InlineData("a.gif")]
    public void A_dropped_picture_opens_without_a_notice(string name)
    {
        var session = Session();

        var opened = Assert.Single(session.Drop([File_(name)]));

        Assert.True(opened.Success);
        Assert.True(session.IsImage);
        Assert.Equal("", session.Shell.Status.Text);
        Assert.False(session.CanCapture);
        Assert.False(session.CanClipSave);
    }

    [Fact]
    public void The_arrows_walk_the_pictures_of_the_folder_in_counting_order()
    {
        var first = File_("2.png");
        var second = File_("10.png");
        File_("5.mp4");
        var session = Session();
        session.Open(first);

        session.SkipForward();
        Assert.Equal(second, session.Current?.Path);
        session.SkipForward();
        Assert.Equal(second, session.Current?.Path);
        session.SkipBack();
        Assert.Equal(first, session.Current?.Path);
    }

    [Fact]
    public void A_folder_of_videos_does_not_list_its_pictures()
    {
        File_("poster.jpg");
        var session = Session();
        _engine.VideoCodec = "h264";

        session.Open(File_("episode 1.mp4"));

        Assert.Single(session.FolderEpisodes);
    }

    [Fact]
    public void Of_a_video_and_a_picture_dropped_together_the_video_opens()
    {
        var video = File_("z.mp4");
        var session = Session();

        _engine.VideoCodec = "h264";
        session.Drop([File_("a.png"), video]);

        Assert.Equal(video, session.Current?.Path);
    }

    [Fact]
    public void A_picture_leaves_no_place_to_resume()
    {
        var session = Session();
        var picture = File_("a.gif");
        session.Open(picture);
        _engine.Seek(1);

        session.Checkpoint("pause");

        Assert.Null(session.Resume.Continue);
    }
}
