using System.Diagnostics;
using System.Text.Json;
using VideoPlayer.Core.Shell;

namespace VideoPlayer.Core.Playback;

public sealed record YouTubeListItem(string Id, string Title);

public sealed record YouTubeListSaveResult(bool Success, string Status);

public sealed record YouTubeLinkAddResult(bool Success, string Status, int Added);

public interface IYouTubeTextProcess
{
    (int ExitCode, string Output) Run(string executable, IReadOnlyList<string> arguments);
}

/// <summary>
/// One saved YouTube list. The videos of a playlist and single videos are added at its end.
/// Cookie and credential options are never included. Playback still uses --no-playlist.
/// </summary>
public sealed class YouTubeListStore
{
    public const int MaxItems = 200;
    public const string DefaultTitle = "저장한 영상";
    private readonly List<YouTubeListItem> _items = [];

    public string Title { get; private set; } = DefaultTitle;

    public IReadOnlyList<YouTubeListItem> Items => _items;

    public void Replace(string? title, IReadOnlyList<YouTubeListItem> items)
    {
        Title = string.IsNullOrWhiteSpace(title) ? DefaultTitle : title.Trim();
        _items.Clear();
        foreach (var item in items.Where(item => item?.Id is not null))
        {
            Add(item.Id, item.Title, front: false);
            if (_items.Count >= MaxItems)
            {
                break;
            }
        }
    }

    /// <summary>Gives an item a real title only while it still carries its id as the title.</summary>
    public bool Retitle(string id, string title)
    {
        var index = _items.FindIndex(item => item.Id == id && item.Title == item.Id);
        if (index < 0 || string.IsNullOrWhiteSpace(title))
        {
            return false;
        }

        _items[index] = _items[index] with { Title = title.Trim() };
        return true;
    }

    public bool Remove(string id) => _items.RemoveAll(item => item.Id == id) > 0;

    public void Clear() => _items.Clear();

    public void Add(string id, string? title, bool front)
    {
        if (YouTubeUrl.TryGetVideoId(YouTubeUrl.WatchUrl(id)) != id)
        {
            return;
        }

        _items.RemoveAll(item => item.Id == id);
        var label = string.IsNullOrWhiteSpace(title) ? id : title.Trim();
        if (front)
        {
            _items.Insert(0, new YouTubeListItem(id, label));
        }
        else
        {
            _items.Add(new YouTubeListItem(id, label));
        }

        if (_items.Count > MaxItems)
        {
            _items.RemoveRange(MaxItems, _items.Count - MaxItems);
        }
    }

    public string ToJson() => JsonSerializer.Serialize(new Snapshot(Title, _items), JsonOptions);

    public static YouTubeListStore FromJson(string? json)
    {
        var store = new YouTubeListStore();
        if (string.IsNullOrWhiteSpace(json))
        {
            return store;
        }

        try
        {
            var snapshot = JsonSerializer.Deserialize<Snapshot>(json, JsonOptions);
            if (snapshot?.Items is null)
            {
                return store;
            }

            store.Replace(snapshot.Title, snapshot.Items);
        }
        catch (JsonException)
        {
            return new YouTubeListStore();
        }

        return store;
    }

    private sealed record Snapshot(string? Title, List<YouTubeListItem>? Items);

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true
    };
}

public static class YouTubeListSave
{
    public const string MenuHeader = "유튜브 목록에 추가";
    public const string SavedHeader = "저장된 유튜브";
    public const string OpenAtStartLabel = "시작할 때 목록 열기";
    public const string EmptyLabel = "저장된 영상이 없습니다.";
    public const string EmptyList = "저장할 영상이 없습니다.";
    public const string NoLinks = "유튜브 링크가 없습니다.";

    public const string AlreadyListed = "이미 목록에 있는 영상입니다.";

    public const string NoLinkHint = "youtube.com 또는 youtu.be 주소를 붙여 넣어 주세요.";

    /// <summary>True for the notes about links that were already listed; those are not a failed paste.</summary>
    public static bool IsDuplicateNote(string status)
        => status == AlreadyListed || status.StartsWith("이미 있는 ", StringComparison.Ordinal);
    public const string ListFull = "목록은 최대 200개까지 저장됩니다.";

    /// <summary>How many videos the 저장된 유튜브 submenu lists. The row above them counts the rest.</summary>
    public const int MenuRows = 15;

    /// <summary>The end of the list, in its order: a new video goes to the end, and the one just added is the one looked for.</summary>
    public static IReadOnlyList<YouTubeListItem> MenuItems(IReadOnlyList<YouTubeListItem> items) => items.TakeLast(MenuRows).ToList();

    public static string MoreLabel(int count) => $"외 {count - MenuRows}개 · 유튜브 목록 열기…에서 모두 보기";

    /// <summary>What a row shows. A video without a title shows its id and why; that text is never saved as its title.</summary>
    public static string DisplayTitle(YouTubeListItem item, bool loading = false)
        => item.Title != item.Id ? item.Title : loading ? $"제목 불러오는 중… ({item.Id})" : $"제목 없음 ({item.Id})";

    public static bool CanSave(string? pageUrl)
        => YouTubeUrl.IsYouTube(pageUrl) || YouTubeUrl.TryGetPlaylistId(pageUrl) is not null;

    public static IReadOnlyList<string> PlaylistArguments(string pageUrl)
        => ["--ignore-config", "--flat-playlist", "--no-warnings", "--encoding", "utf-8", "--print", "%(playlist_title)s\t%(id)s\t%(title)s", pageUrl];

    /// <summary>
    /// Adds the open video, or every video of its playlist, to the end of the list. What is already listed stays where it is.
    /// The status is the sentence to show, also after a success.
    /// </summary>
    public static YouTubeListSaveResult Save(
        YouTubeListStore store,
        string? pageUrl,
        string? knownTitle,
        string? ytdlpPath,
        IYouTubeTextProcess process)
    {
        if (!CanSave(pageUrl) || pageUrl is null)
        {
            return Fail(UiCopy.YouTubeLoadFailed);
        }

        if (YouTubeUrl.TryGetPlaylistId(pageUrl) is not null)
        {
            return SavePlaylist(store, pageUrl, ytdlpPath, process);
        }

        var id = YouTubeUrl.TryGetVideoId(pageUrl);
        if (id is null)
        {
            return Fail(UiCopy.YouTubeLoadFailed);
        }

        var title = YouTubeTitle.IsResolved(knownTitle, pageUrl) ? knownTitle!.Trim() : id;
        return AddToEnd(store, [new YouTubeListItem(id, title)]);
    }

    public static (string? Title, IReadOnlyList<YouTubeListItem> Items) Parse(string? output)
    {
        var items = new List<YouTubeListItem>();
        string? title = null;
        if (string.IsNullOrWhiteSpace(output))
        {
            return (null, items);
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var rawLine in output.Split('\n', '\r'))
        {
            // One more than fits, so that a longer playlist is reported as cut.
            if (items.Count > YouTubeListStore.MaxItems)
            {
                break;
            }

            var line = rawLine.Trim();
            var first = line.IndexOf('\t');
            var second = first >= 0 ? line.IndexOf('\t', first + 1) : -1;
            if (first <= 0 || second < 0)
            {
                continue;
            }

            var playlistTitle = line[..first].Trim();
            var id = line[(first + 1)..second].Trim();
            var videoTitle = line[(second + 1)..].Trim();
            if (YouTubeUrl.TryGetVideoId(YouTubeUrl.WatchUrl(id)) != id || !seen.Add(id))
            {
                continue;
            }

            if (title is null && playlistTitle.Length > 0 && !playlistTitle.Equals("NA", StringComparison.Ordinal))
            {
                title = playlistTitle;
            }

            items.Add(new YouTubeListItem(id, videoTitle.Length == 0 || videoTitle.Equals("NA", StringComparison.Ordinal) ? id : videoTitle));
        }

        return (title, items);
    }

    private static YouTubeListSaveResult SavePlaylist(
        YouTubeListStore store,
        string pageUrl,
        string? ytdlpPath,
        IYouTubeTextProcess process)
    {
        var expanded = ExpandPlaylist(pageUrl, ytdlpPath, process);
        if (expanded.Failure is { } failure)
        {
            return failure;
        }

        if (store.Items.Count == 0)
        {
            // The playlist names an empty list only; a list with videos in it keeps its own name.
            store.Replace(expanded.Title, []);
        }

        return AddToEnd(store, expanded.Items);
    }

    private static YouTubeListSaveResult AddToEnd(YouTubeListStore store, IReadOnlyList<YouTubeListItem> wanted)
    {
        var (added, _, full) = Append(store, wanted);
        if (added == 0)
        {
            return full ? Fail(ListFull) : new YouTubeListSaveResult(true, AlreadyListed);
        }

        return new YouTubeListSaveResult(true, full ? $"{UiCopy.YouTubeListSaved} {ListFull}" : UiCopy.YouTubeListSaved);
    }

    // The one way into the list: new videos go to the end, listed ones keep their place and only get a title they were still missing.
    private static (int Added, int Listed, bool Full) Append(YouTubeListStore store, IReadOnlyList<YouTubeListItem> wanted)
    {
        var before = store.Items.Select(item => item.Id).ToHashSet(StringComparer.Ordinal);
        foreach (var item in wanted)
        {
            if (before.Contains(item.Id))
            {
                store.Retitle(item.Id, item.Title);
                continue;
            }

            store.Add(item.Id, item.Title, front: false);
        }

        var ids = wanted.Select(item => item.Id).Distinct(StringComparer.Ordinal).ToList();
        var listed = ids.Count(id => before.Contains(id));
        var added = ids.Count(id => !before.Contains(id) && store.Items.Any(item => item.Id == id));
        return (added, listed, added + listed < ids.Count);
    }

    /// <summary>
    /// Adds every video named in pasted text to the end of the saved list, without duplicates. A playlist-only link is
    /// expanded with yt-dlp and its videos are added too. Existing items are kept.
    /// </summary>
    public static YouTubeLinkAddResult AddLinks(
        YouTubeListStore store,
        string? text,
        string? ytdlpPath,
        IYouTubeTextProcess process)
    {
        var scan = YouTubeLinks.Scan(text);
        if (scan.IsEmpty)
        {
            return new YouTubeLinkAddResult(false, NoLinks, 0);
        }

        var wanted = new List<YouTubeListItem>();
        string? failure = null;
        foreach (var entry in scan.Entries)
        {
            if (entry.VideoId is { } id)
            {
                wanted.Add(new YouTubeListItem(id, id));
                continue;
            }

            var expanded = ExpandPlaylist(entry.PlaylistUrl!, ytdlpPath, process);
            if (expanded.Failure is { } failed)
            {
                failure ??= failed.Status;
                continue;
            }

            wanted.AddRange(expanded.Items);
        }

        var (added, listed, full) = Append(store, wanted);
        if (added == 0 && (failure is not null || full))
        {
            return new YouTubeLinkAddResult(false, failure ?? ListFull, 0);
        }

        var note = failure ?? (full ? ListFull : listed == 0 ? "" : added == 0 ? AlreadyListed : $"이미 있는 {listed}개는 건너뛰었습니다.");
        return new YouTubeLinkAddResult(true, note, added);
    }

    private static (YouTubeListSaveResult? Failure, string? Title, IReadOnlyList<YouTubeListItem> Items) ExpandPlaylist(
        string pageUrl,
        string? ytdlpPath,
        IYouTubeTextProcess process)
    {
        if (string.IsNullOrWhiteSpace(ytdlpPath))
        {
            return (Fail(UiCopy.YtDlpRequired), null, []);
        }

        var arguments = PlaylistArguments(pageUrl);
        try
        {
            var (exitCode, output) = process.Run(ytdlpPath, arguments);
            if (exitCode != 0)
            {
                return (Fail(UiCopy.YouTubePlaylistFailed), null, []);
            }

            var (title, items) = Parse(output);
            return items.Count == 0 ? (Fail(EmptyList), null, []) : (null, title, items);
        }
        catch (Exception)
        {
            return (Fail(UiCopy.YouTubePlaylistFailed), null, []);
        }
    }

    private static YouTubeListSaveResult Fail(string status) => new(false, status);

    private const int ProcessTimeoutMilliseconds = 60_000;

    public static IReadOnlyList<string> TitleArguments(string id)
        => ["--ignore-config", "--no-warnings", "--encoding", "utf-8", "--no-playlist", "--skip-download", "--print", "%(title)s", YouTubeUrl.WatchUrl(id)];

    /// <summary>The video's real title, or null when yt-dlp is missing, fails, or has nothing better than the id.</summary>
    public static string? ResolveTitle(string id, string? ytdlpPath, IYouTubeTextProcess process)
    {
        if (string.IsNullOrWhiteSpace(ytdlpPath))
        {
            return null;
        }

        try
        {
            var (exitCode, output) = process.Run(ytdlpPath, TitleArguments(id));
            if (exitCode != 0)
            {
                return null;
            }

            var line = output.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                .FirstOrDefault();
            if (string.IsNullOrWhiteSpace(line) || line == id)
            {
                return null;
            }

            return line.Length > 200 ? line[..200] : line;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private sealed class YouTubeListProcess : IYouTubeTextProcess
    {
        public static readonly YouTubeListProcess Instance = new();

        public (int ExitCode, string Output) Run(string executable, IReadOnlyList<string> arguments)
        {
            var start = new ProcessStartInfo
            {
                FileName = executable,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = System.Text.Encoding.UTF8
            };

            // Korean video and playlist titles must survive the pipe.
            start.Environment["PYTHONUTF8"] = "1";
            start.Environment["PYTHONIOENCODING"] = "utf-8";
            foreach (var argument in arguments)
            {
                start.ArgumentList.Add(argument);
            }

            using var process = System.Diagnostics.Process.Start(start);
            if (process is null)
            {
                return (-1, "");
            }

            var stdout = process.StandardOutput.ReadToEndAsync();
            var stderr = process.StandardError.ReadToEndAsync();
            if (!process.WaitForExit(ProcessTimeoutMilliseconds))
            {
                try
                {
                    process.Kill(entireProcessTree: true);
                }
                catch (InvalidOperationException)
                {
                }

                return (-1, "");
            }

            _ = stderr.GetAwaiter().GetResult();
            return (process.ExitCode, stdout.GetAwaiter().GetResult());
        }
    }

    public static IYouTubeTextProcess Process { get; } = YouTubeListProcess.Instance;
}
