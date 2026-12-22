namespace VideoPlayer.Core.Playback;

/// <summary>
/// The title of the file that is open, from mpv's media-title reports.
/// A report that arrives after <see cref="Open"/> but before the new file starts still names the previous file and is dropped.
/// For a YouTube link the real title, once it has arrived, stays through a reload of the same link (the hardware-decode retry
/// loads the address again and mpv reports the address placeholder until yt-dlp answers).
/// </summary>
public sealed class MediaTitleTracker
{
    private bool _awaitsStart;

    public string? Title { get; private set; }

    /// <summary>A new file is being opened: forget the title and wait for that file to start.</summary>
    public void Open()
    {
        Title = null;
        _awaitsStart = true;
    }

    /// <summary>mpv started loading a file (its start-file event).</summary>
    public void FileStarted() => _awaitsStart = false;

    /// <summary>mpv reported a media-title. <paramref name="youTubeUrl"/> is the open address when it is a YouTube link.</summary>
    public void Report(string? mediaTitle, string? youTubeUrl)
    {
        if (_awaitsStart)
        {
            return;
        }

        if (youTubeUrl is not null)
        {
            Title = YouTubeTitle.Keep(Title, mediaTitle, youTubeUrl);
        }
        else if (!string.IsNullOrWhiteSpace(mediaTitle))
        {
            Title = mediaTitle;
        }
    }
}
