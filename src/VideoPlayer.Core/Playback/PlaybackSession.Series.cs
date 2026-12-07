using VideoPlayer.Core.Capture;
using VideoPlayer.Core.Clip;
using VideoPlayer.Core.Library;
using VideoPlayer.Core.Media;
using VideoPlayer.Core.Safety;
using VideoPlayer.Core.Series;
using VideoPlayer.Core.Shell;
using VideoPlayer.Core.Skip;
using VideoPlayer.Core.Subtitles;

namespace VideoPlayer.Core.Playback;

public sealed partial class PlaybackSession
{
    public SeriesShow OpenSeriesFolder(string folder)
    {
        var show = SeriesScanner.Scan(folder);
        _flatEpisodes = show.Seasons.SelectMany(s => s.Episodes).ToList();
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
                _flatEpisodes = show.Seasons.SelectMany(s => s.Episodes).ToList();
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
