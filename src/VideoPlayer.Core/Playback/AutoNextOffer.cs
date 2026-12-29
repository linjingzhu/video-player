namespace VideoPlayer.Core.Playback;

/// <summary>Natural-end auto-next with a 5 second cancel window. Does not fire from last-10s complete.</summary>
public sealed class AutoNextOffer
{
    public static readonly TimeSpan CancelWindow = TimeSpan.FromSeconds(5);

    public bool Pending { get; private set; }
    public bool Cancelled { get; private set; }
    public string? NextPath { get; private set; }
    public DateTimeOffset StartedAt { get; private set; }

    public void Begin(string nextPath, DateTimeOffset now)
    {
        if (Cancelled || Pending || string.IsNullOrWhiteSpace(nextPath))
        {
            return;
        }

        Pending = true;
        NextPath = nextPath;
        StartedAt = now;
    }

    public void Cancel()
    {
        Cancelled = true;
        Pending = false;
    }

    /// <summary>A seek away from the end drops the running offer, but keeps a cancel the person already made for this title.</summary>
    public void Withdraw()
    {
        Pending = false;
        NextPath = null;
    }

    public void ResetForNewTitle()
    {
        Pending = false;
        Cancelled = false;
        NextPath = null;
    }

    /// <summary>Somebody is still busy with the video that ended (a sheet, a menu or a dialog is open): the seconds start again when that closes.</summary>
    public void Hold(DateTimeOffset now) => StartedAt = now;

    public bool ShouldAdvance(DateTimeOffset now)
        => Pending && !Cancelled && NextPath is not null && now - StartedAt >= CancelWindow;

    public TimeSpan Remaining(DateTimeOffset now)
    {
        if (!Pending)
        {
            return TimeSpan.Zero;
        }

        var left = CancelWindow - (now - StartedAt);
        return left < TimeSpan.Zero ? TimeSpan.Zero : left;
    }
}
