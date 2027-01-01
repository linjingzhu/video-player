using VideoPlayer.Core.Capture;
using VideoPlayer.Core.Clip;
using VideoPlayer.Core.Library;
using VideoPlayer.Core.Media;
using VideoPlayer.Core.Safety;
using VideoPlayer.Core.Series;
using VideoPlayer.Core.Shell;
using VideoPlayer.Core.Subtitles;

namespace VideoPlayer.Core.Playback;

public sealed partial class PlaybackSession
{
    // Episodes, or the single video that is open, taken out of the playlist panel. Only the list is changed (also what next/previous walk); the files stay on disk.
    // The choice lasts until a folder is opened or that video is opened again.
    private readonly HashSet<string> _removedEpisodes = new(StringComparer.FromComparison(PathValidator.PathComparison));

    public bool IsEpisodeRemoved(string path) => _removedEpisodes.Contains(path);

    public void RemoveEpisode(string path)
    {
        if (_removedEpisodes.Add(path))
        {
            OfferEpisodeUndo(path, _flatEpisodes);
            // The one that is playing keeps its place until another is opened, so that next and previous still know where they are.
            _flatEpisodes = _flatEpisodes
                .Where(episode => !IsEpisodeRemoved(episode.Path) || string.Equals(episode.Path, Current?.Path, PathValidator.PathComparison))
                .ToList();
        }
    }

    /// <summary>Takes the 이어보기 row out of the panel. The video still resumes at its saved position when it is opened.</summary>
    public void RemoveContinueWatching()
    {
        if (Resume.Continue is { } removed)
        {
            _undoRemoval = () => Resume.RestoreContinue(removed);
        }

        Resume.DismissContinue();
        RefreshSidebar();
        Persist();
    }

    // What ClearPlaylist took out. It stays away while its video plays on, also when another folder is opened; the next video that is opened
    // ends that, so that the videos beside it are listed. Only these: a row removed later from another folder's list is a choice of its own.
    private HashSet<string>? _cleared;

    /// <summary>
    /// Empties the panel: videos, 이어보기 and recent series. Files, saved positions and the video that is playing stay. All of it comes
    /// back with one <see cref="UndoRemoval"/>, so nobody has to be asked first.
    /// </summary>
    public void ClearPlaylist()
    {
        var removed = _removedEpisodes.ToList();
        var episodes = _flatEpisodes;
        var order = _episodeOrder;
        var cleared = _cleared;
        var recent = RecentSeries.Items.ToList();
        var pointer = Resume.Continue;

        foreach (var episode in _drill.Shows.SelectMany(show => show.Seasons).SelectMany(season => season.Episodes).Concat(_flatEpisodes).ToList())
        {
            RemoveEpisode(episode.Path);
        }

        if (Current is { } current)
        {
            RemoveEpisode(current.Path);
        }

        _flatEpisodes = [];
        _episodeOrder = [];
        _cleared = new HashSet<string>(_removedEpisodes, _removedEpisodes.Comparer);
        AutoNextOffer.Withdraw();
        RecentSeries.Clear();
        Resume.DismissContinue(Current?.Key);
        _undoRemoval = () =>
        {
            _removedEpisodes.Clear();
            _removedEpisodes.UnionWith(removed);
            _flatEpisodes = episodes;
            _episodeOrder = order;
            _cleared = cleared;
            for (var i = 0; i < recent.Count; i++)
            {
                RecentSeries.Restore(recent[i], i);
            }

            if (pointer is not null)
            {
                Resume.RestoreContinue(pointer);
            }
            else
            {
                Resume.AllowContinue();
            }
        };
        RefreshSidebar();
        Persist();
    }

    /// <summary>Returns what puts the empty list back when the video then fails to open.</summary>
    private Action StartFreshListAfterClear()
    {
        if (_cleared is not { } cleared)
        {
            return () => { };
        }

        var episodes = _flatEpisodes;
        var undo = _undoRemoval;
        _cleared = null;
        _removedEpisodes.ExceptWith(cleared);
        return () =>
        {
            _cleared = cleared;
            _removedEpisodes.UnionWith(cleared);
            _flatEpisodes = episodes;
            _undoRemoval = undo;
        };
    }

    public void RemoveRecentSeries(string folderPath)
    {
        var items = RecentSeries.Items.ToList();
        if (RecentSeries.Remove(folderPath) > 0)
        {
            var index = items.FindIndex(item => string.Equals(item.FolderPath, folderPath, PathValidator.PathComparison));
            _undoRemoval = () => RecentSeries.Restore(items[index], index);
            RefreshSidebar();
            Persist();
        }
    }

    // The order the person dragged the rows into; empty means the order of the scan. Rows not listed keep their scan order after the listed ones.
    private List<string> _episodeOrder = [];

    public List<SeriesEpisode> OrderEpisodes(IEnumerable<SeriesEpisode> episodes)
    {
        var list = episodes.ToList();
        if (_episodeOrder.Count == 0)
        {
            return list;
        }

        var position = new Dictionary<string, int>(StringComparer.FromComparison(PathValidator.PathComparison));
        for (var i = 0; i < _episodeOrder.Count; i++)
        {
            position[_episodeOrder[i]] = i;
        }

        return list.OrderBy(episode => position.TryGetValue(episode.Path, out var index) ? index : int.MaxValue).ToList();
    }

    /// <summary>
    /// Moves one episode to stand before another, or behind the last one of its folder when <paramref name="beforePath"/> is null: the
    /// panel lists one folder, and the seasons after it keep their place. Next and previous follow the new order.
    /// </summary>
    public bool MoveEpisode(string path, string? beforePath)
    {
        var paths = _flatEpisodes.Select(episode => episode.Path).ToList();
        var from = paths.FindIndex(p => string.Equals(p, path, PathValidator.PathComparison));
        if (from < 0)
        {
            return false;
        }

        paths.RemoveAt(from);
        var to = beforePath is not null
            ? paths.FindIndex(p => string.Equals(p, beforePath, PathValidator.PathComparison))
            : paths.FindLastIndex(p => PathValidator.IsSameDirectory(p, path)) is >= 0 and var last ? last + 1 : from;
        if (to < 0)
        {
            return false;
        }

        paths.Insert(to, path);
        if (paths.SequenceEqual(_flatEpisodes.Select(episode => episode.Path)))
        {
            return false;
        }

        _episodeOrder = paths;
        _flatEpisodes = OrderEpisodes(_flatEpisodes);
        return true;
    }

    private List<SeriesEpisode> FlattenEpisodes(SeriesShow show)
        => OrderEpisodes(show.Seasons.SelectMany(s => s.Episodes).Where(episode => !IsEpisodeRemoved(episode.Path)));

    /// <summary>The whole show when the file belongs to one that is loaded, otherwise the videos beside it.</summary>
    private List<SeriesEpisode> EpisodesAround(string path)
    {
        var show = _drill.Shows.FirstOrDefault(loaded => loaded.Seasons
            .SelectMany(season => season.Episodes)
            .Any(episode => string.Equals(episode.Path, path, PathValidator.PathComparison)));
        return show is not null
            ? FlattenEpisodes(show)
            : OrderEpisodes((SupportedFormats.IsImage(path) ? SeriesScanner.ImageSiblings(path) : SeriesScanner.Siblings(path))
                .Where(episode => !IsEpisodeRemoved(episode.Path)));
    }

    /// <summary>
    /// Opens a folder the person picked. A folder that is gone or on the network says so in the status line; a folder that is gone
    /// also leaves the recent list.
    /// </summary>
    public bool TryOpenSeriesFolder(string folder)
    {
        var check = PathValidator.ValidateLocalFilePath(folder);
        if (!check.Success || check.FullPath is null)
        {
            Shell.Status.Fail(check.Error ?? UiCopy.FolderMissing);
            return false;
        }

        if (!Directory.Exists(check.FullPath))
        {
            Shell.Status.Fail(UiCopy.FolderMissing);
            if (RecentSeries.Remove(folder) > 0)
            {
                _undoRemoval = null;
                RefreshSidebar();
                Persist();
            }

            return false;
        }

        OpenSeriesFolder(check.FullPath);
        return true;
    }

    public SeriesShow OpenSeriesFolder(string folder)
    {
        var show = SeriesScanner.Scan(folder);
        if (show.Seasons.Count == 0)
        {
            // Nothing to play in it: the page says so, and neither the list in use nor the recent series change.
            _drill.OpenEmpty(show.RootPath);
            RefreshSeriesPanel();
            return show;
        }

        _removedEpisodes.Clear();
        if (_cleared is not null)
        {
            // Another folder does not bring back what was cleared while its video plays on. What it holds itself is wanted.
            _cleared.ExceptWith(show.Seasons.SelectMany(season => season.Episodes).Select(episode => episode.Path));
            _removedEpisodes.UnionWith(_cleared);
        }

        _undoRemoval = null;
        _episodeOrder = [];
        _flatEpisodes = FlattenEpisodes(show);
        _drill.AddOrUpdate(show);
        _drill.ReplaceShows(MergeShows(show));
        RecentSeries.Add(show.RootPath, show.Name);
        RefreshSidebar();
        RefreshSeriesPanel();
        Persist();
        return show;
    }

    public void DrillInto(SeriesListItem item)
    {
        if (item.Kind == "show")
        {
            var show = _drill.Shows.FirstOrDefault(s => string.Equals(s.RootPath, item.Path, PathValidator.PathComparison));
            if (show is not null)
            {
                _undoRemoval = null;
                _flatEpisodes = FlattenEpisodes(show);
                _drill.OpenShow(show);
            }
        }
        else if (item.Kind == "season" && _drill.Show is { } currentShow)
        {
            var season = currentShow.Seasons.FirstOrDefault(s => string.Equals(s.FolderPath, item.Path, PathValidator.PathComparison));
            if (season is not null)
            {
                _drill.OpenSeason(season);
            }
        }
        else if (item.Kind.StartsWith("episode", StringComparison.Ordinal) && item.Path is not null)
        {
            Open(item.Path);
            Shell.Screen = ShellScreen.Main;
        }

        RefreshSeriesPanel();
    }

    public void SeriesBack()
    {
        _drill.Back();
        RefreshSeriesPanel();
    }

    public void PlayNextEpisode() => PlayAdjacentEpisode(+1);

    public void PlayPreviousEpisode() => PlayAdjacentEpisode(-1);

    public void CancelAutoNext() => AutoNextOffer.Cancel();
}
