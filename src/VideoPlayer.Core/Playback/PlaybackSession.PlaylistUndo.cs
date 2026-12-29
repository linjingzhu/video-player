using VideoPlayer.Core.Safety;
using VideoPlayer.Core.Series;

namespace VideoPlayer.Core.Playback;

public sealed partial class PlaybackSession
{
    // Puts back what was last taken out of the playlist panel: one row, or all of them after 비우기. Only one step, and a new list ends the offer.
    private Action? _undoRemoval;

    public bool CanUndoRemoval => _undoRemoval is not null;

    public bool UndoRemoval()
    {
        if (_undoRemoval is not { } undo)
        {
            return false;
        }

        _undoRemoval = null;
        undo();
        RefreshSidebar();
        Persist();
        return true;
    }

    private void OfferEpisodeUndo(string path, IReadOnlyList<SeriesEpisode> before)
        => _undoRemoval = () =>
        {
            _removedEpisodes.Remove(path);
            var index = IndexOfPath(before, path);
            if (index < 0 || IndexOfPath(_flatEpisodes, path) >= 0)
            {
                return;
            }

            // Another row may have moved or gone since: stand before the first of the old followers that is still there.
            var list = _flatEpisodes.ToList();
            var follower = before.Skip(index + 1).Select(episode => IndexOfPath(list, episode.Path)).FirstOrDefault(found => found >= 0, -1);
            list.Insert(follower < 0 ? list.Count : follower, before[index]);
            _flatEpisodes = list;
            if (_episodeOrder.Count > 0)
            {
                // Rows dragged since then left an order without this one; the panel and next/previous must agree on its place.
                _episodeOrder = list.Select(episode => episode.Path).ToList();
            }
        };

    private static int IndexOfPath(IReadOnlyList<SeriesEpisode> episodes, string path)
    {
        for (var i = 0; i < episodes.Count; i++)
        {
            if (string.Equals(episodes[i].Path, path, PathValidator.PathComparison))
            {
                return i;
            }
        }

        return -1;
    }
}
