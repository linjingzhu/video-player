using System.Xml.Linq;
using VideoPlayer.Core.Playback;

namespace VideoPlayer.Tests;

/// <summary>Does the start page offer the video somebody stopped yesterday, and only when it can be opened?</summary>
public class StartPageTests
{
    private const string Name = "봄날의 기록 S01E02 약속.mkv";

    [Fact]
    public void The_video_that_was_stopped_is_offered_with_its_place_after_a_restart()
    {
        using var workspace = new TempWorkspace();
        Assert.Null(Session(workspace).ContinueOffer());

        WatchUntil(workspace, 125);
        var (title, position) = Session(workspace).ContinueOffer()!.Value;

        Assert.Equal("E02 · 봄날의 기록 S01E02 약속", title);
        Assert.Equal(125, position);
        Assert.Equal("00:02:05부터", string.Format(Core.Shell.UiCopy.ContinueFrom, Core.Shell.TransportState.Format(position)));
    }

    [Fact]
    public void A_video_whose_file_is_gone_is_not_offered()
    {
        using var workspace = new TempWorkspace();
        var video = WatchUntil(workspace, 125);
        File.Delete(video);

        Assert.Null(Session(workspace).ContinueOffer());
    }

    /// <summary>Somebody who empties 최근 파일 does not want to read the last video on the first screen. Its place is kept, as always.</summary>
    [Fact]
    public void Emptying_the_recent_files_takes_the_offer_away_and_keeps_the_place()
    {
        using var workspace = new TempWorkspace();
        var video = WatchUntil(workspace, 125);
        var session = Session(workspace);
        session.ClearRecentFiles();
        Assert.Null(session.ContinueOffer());

        var engine = new FakeMediaEngine { Duration = 600 };
        var again = new PlaybackSession(engine, workspace.Data);
        Assert.Null(again.ContinueOffer());
        again.Open(video);
        Assert.Equal(125, engine.Position);
    }

    [Fact]
    public void The_row_stands_in_the_start_page_and_a_long_title_never_pushes_the_place_out()
    {
        XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";
        var window = XDocument.Parse(RepoSources.Read("src/VideoPlayer.App/MainWindow.xaml"));
        XElement Named(string name) => window.Descendants().Single(element => (string?)element.Attribute(x + "Name") == name);

        Assert.Contains(Named("EmptyStartPanel"), Named("EmptyResumeButton").Ancestors());
        Assert.NotNull(Named("EmptyResumeButton").Attribute("MaxWidth"));
        Assert.Equal("CharacterEllipsis", (string?)Named("EmptyResumeTitle").Attribute("TextTrimming"));
        Assert.Equal("Right", (string?)Named("EmptyResumePlace").Attribute("DockPanel.Dock"));
    }

    private static string WatchUntil(TempWorkspace workspace, double seconds)
    {
        var video = workspace.File(Name, [1]);
        var session = Session(workspace);
        Assert.True(session.Open(video).Success);
        session.SeekAbsolute(seconds);
        session.Checkpoint("exit");
        return video;
    }

    private static PlaybackSession Session(TempWorkspace workspace) => new(new FakeMediaEngine { Duration = 600 }, workspace.Data);
}
