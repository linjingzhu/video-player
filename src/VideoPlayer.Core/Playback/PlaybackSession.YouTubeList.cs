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

    public YouTubeLinkAddResult AddYouTubeLinks(string? text, string? ytdlpPath)
        => AddYouTubeLinks(text, ytdlpPath, YouTubeListSave.Process);

    public YouTubeLinkAddResult AddYouTubeLinks(string? text, string? ytdlpPath, IYouTubeTextProcess process)
    {
        var result = YouTubeListSave.AddLinks(YouTubeList, text, ytdlpPath, process);
        // Also when nothing was new: a playlist can bring the title a listed video was still missing.
        if (result.Success)
        {
            PersistYouTubeList();
        }

        return result;
    }

    public bool ApplyYouTubeTitle(string id, string title)
    {
        if (!YouTubeList.Retitle(id, title))
        {
            return false;
        }

        PersistYouTubeList();
        RefreshSidebar();
        return true;
    }

    public bool RemoveYouTubeListItem(string id)
    {
        if (!YouTubeList.Remove(id))
        {
            return false;
        }

        PersistYouTubeList();
        return true;
    }

    public void ClearYouTubeList()
    {
        YouTubeList.Clear();
        PersistYouTubeList();
    }

    /// <summary>The open video stands in the YouTube list, so it can have one before and one after it.</summary>
    public bool InYouTubeList => YouTubeUrl.TryGetVideoId(Current?.Path) is { } id && YouTubeList.Items.Any(item => item.Id == id);

    private string? YouTubeNeighborUrl(int offset)
    {
        if (Current is not { Kind: MediaSourceKind.HttpUrl } current
            || YouTubeUrl.TryGetVideoId(current.Path) is not { } id)
        {
            return null;
        }

        var items = YouTubeList.Items;
        for (var index = 0; index < items.Count; index++)
        {
            if (items[index].Id != id)
            {
                continue;
            }

            var target = index + offset;
            return target >= 0 && target < items.Count ? YouTubeUrl.WatchUrl(items[target].Id) : null;
        }

        return null;
    }

    private bool OpenNextTitle(string path)
    {
        if (YouTubeUrl.IsYouTube(path))
        {
            return OpenUrl(path).Success;
        }

        Open(path);
        return true;
    }
}
