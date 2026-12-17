using VideoPlayer.Core.Playback;

namespace VideoPlayer.Tests;

// Answers: when the next-title countdown has started and the person seeks back, does the offer go away and start fresh at the
// next ending? (A real-app evaluator rewound during the countdown and the capsule stayed on screen as "다음 화 (0)" while the
// video played on.)
public class AutoNextCountdownTests
{
    private static (PlaybackSession Session, FakeMediaEngine Engine, string First, TempWorkspace Workspace) Episodes()
    {
        var workspace = new TempWorkspace();
        var season = Path.Combine(workspace.Root, "S01");
        Directory.CreateDirectory(season);
        var first = Path.Combine(season, "S01E01.mkv");
        File.WriteAllBytes(first, [1]);
        File.WriteAllBytes(Path.Combine(season, "S01E02.mkv"), [2]);
        var engine = new FakeMediaEngine { Duration = 40 };
        var session = new PlaybackSession(engine, workspace.Data);
        session.OpenSeriesFolder(workspace.Root);
        Assert.True(session.Open(first).Success);
        return (session, engine, first, workspace);
    }

    [Fact]
    public void Seeking_back_during_the_countdown_takes_the_next_title_capsule_away()
    {
        var (session, engine, _, workspace) = Episodes();
        using (workspace)
        {
            engine.Seek(40);
            session.Tick(DateTimeOffset.UtcNow);
            Assert.True(session.AutoNextOffer.Pending);
            Assert.True(session.Shell.NextEpisode.ShowCta);

            session.SeekAbsolute(20);
            session.Tick(DateTimeOffset.UtcNow);

            Assert.False(session.AutoNextOffer.Pending);
            Assert.False(session.Shell.NextEpisode.ShowCta);
            Assert.False(session.Shell.NextEpisode.AutoNextPending);
        }
    }

    [Fact]
    public void Arrow_seeking_back_during_the_countdown_does_the_same()
    {
        var (session, engine, _, workspace) = Episodes();
        using (workspace)
        {
            engine.Seek(40);
            session.Tick(DateTimeOffset.UtcNow);
            Assert.True(session.AutoNextOffer.Pending);

            session.SeekRelative(-15);
            session.Tick(DateTimeOffset.UtcNow);

            Assert.False(session.AutoNextOffer.Pending);
            Assert.False(session.Shell.NextEpisode.ShowCta);
        }
    }

    [Fact]
    public void Reaching_the_end_again_starts_a_new_three_second_window_instead_of_moving_on_at_once()
    {
        var (session, engine, first, workspace) = Episodes();
        using (workspace)
        {
            var t0 = DateTimeOffset.UtcNow;
            engine.Seek(40);
            session.Tick(t0);
            session.SeekAbsolute(20);
            session.Tick(t0.AddSeconds(5));

            engine.Seek(40);
            session.Tick(t0.AddSeconds(10));

            Assert.True(session.AutoNextOffer.Pending);
            Assert.Equal(first, session.Current?.Path);
            session.Tick(t0.AddSeconds(11));
            Assert.Equal(first, session.Current?.Path);
            session.Tick(t0.AddSeconds(14));
            Assert.NotEqual(first, session.Current?.Path);
        }
    }

    [Fact]
    public void Replaying_an_ended_title_is_not_a_cancel_and_the_next_ending_offers_the_next_title_again()
    {
        var (session, engine, first, workspace) = Episodes();
        using (workspace)
        {
            var t0 = DateTimeOffset.UtcNow;
            engine.Seek(40);
            session.Tick(t0);
            Assert.True(session.AutoNextOffer.Pending);

            session.PlayPause();

            Assert.False(session.AutoNextOffer.Pending);
            Assert.False(session.AutoNextOffer.Cancelled);

            engine.Seek(40);
            session.Tick(t0.AddSeconds(10));
            Assert.True(session.AutoNextOffer.Pending);
            Assert.Equal(first, session.Current?.Path);
            session.Tick(t0.AddSeconds(14));
            Assert.NotEqual(first, session.Current?.Path);
        }
    }

    [Fact]
    public void A_cancel_the_person_made_survives_a_seek()
    {
        var (session, engine, first, workspace) = Episodes();
        using (workspace)
        {
            var t0 = DateTimeOffset.UtcNow;
            engine.Seek(40);
            session.Tick(t0);
            session.CancelAutoNext();

            session.SeekAbsolute(20);
            engine.Seek(40);
            session.Tick(t0.AddSeconds(10));
            session.Tick(t0.AddSeconds(20));

            Assert.False(session.AutoNextOffer.Pending);
            Assert.Equal(first, session.Current?.Path);
        }
    }
}
