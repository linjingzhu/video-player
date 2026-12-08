namespace VideoPlayer.Core.Playback;

public sealed partial class PlaybackSession
{
    public YouTubeListStore YouTubeList { get; private set; } = new();

    public YouTubeListSaveResult SaveYouTubeList(string? pageUrl, string? knownTitle, string? ytdlpPath)
        => SaveYouTubeList(pageUrl, knownTitle, ytdlpPath, YouTubeListSave.Process);

    public YouTubeListSaveResult SaveYouTubeList(
        string? pageUrl,
        string? knownTitle,
        string? ytdlpPath,
        IYouTubeTextProcess process)
    {
        var result = YouTubeListSave.Save(YouTubeList, pageUrl, knownTitle, ytdlpPath, process);
        if (result.Success)
        {
            PersistYouTubeList();
        }

        return result;
    }
}
