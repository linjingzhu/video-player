namespace VideoPlayer.Core.Safety;

/// <summary>
/// An error that comes back at every movement of the mouse or every layout pass is told once in a while. Telling it refreshes the window, the
/// refresh brought the next one, and nothing else had its turn any more: the window hung.
/// </summary>
public sealed class FailureRepeat
{
    public const long QuietMilliseconds = 10_000;

    private readonly Dictionary<string, long> _told = [];

    /// <summary><paramref name="now"/> counts milliseconds and never goes back, as <see cref="Environment.TickCount64"/> does.</summary>
    public bool IsNews(Exception exception, long now)
    {
        // The words of an error can differ each time (a position, a handle); its kind and its place do not.
        var kind = $"{exception.GetType()} {exception.TargetSite}";
        if (_told.TryGetValue(kind, out var at) && now - at < QuietMilliseconds)
        {
            return false;
        }

        _told[kind] = now;
        return true;
    }
}
