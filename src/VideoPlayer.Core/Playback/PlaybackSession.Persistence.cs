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
    private void RefreshSeriesPanel()
    {
        SyncFileOnlyFeatures();
        Shell.Series.Enabled = CanUseSeriesTree;
        Shell.Series.Level = _drill.Level;
        Shell.Series.Heading = _drill.Heading();
        Shell.Series.Items = [.. _drill.ListItems(Resume, Current is { Kind: MediaSourceKind.LocalFile } cur ? cur.Path : null)];
    }

    private void SyncFileOnlyFeatures()
        => FileOnlyFeatures.Apply(Shell.FileOnly, SourceKind, Engine.IsOpen);

    private IEnumerable<SeriesShow> MergeShows(SeriesShow incoming)
    {
        var map = _drill.Shows.ToDictionary(s => s.RootPath, StringComparer.OrdinalIgnoreCase);
        map[incoming.RootPath] = incoming;
        return map.Values;
    }

    private void MarkVolumeDirty()
    {
        Settings.SetVolume(_unmutedVolume, _muted);
        _volumeDueAt = VolumePersist.DueAt(DateTimeOffset.UtcNow);
    }

    private void FlushVolume(DateTimeOffset now)
    {
        if (!VolumePersist.ShouldWrite(now, _volumeDueAt))
        {
            return;
        }

        if (!_canWriteSettings)
        {
            _volumeDueAt = null;
            return;
        }

        if (SessionFiles.TryWrite(DataDirectory, AppSettings.FileName, Settings.ToJson()))
        {
            _volumeDueAt = null;
        }
    }

    private void LoadPersisted()
    {
        Resume = ResumeStore.FromJson(ReadOptional("resume.json", out _canWriteResume));
        Recent = RecentStore.FromJson(ReadOptional("recent.json", out _canWriteRecent));
        RecentSeries = RecentSeriesStore.FromJson(ReadOptional("recent-series.json", out _canWriteRecentSeries));
        Window = WindowMemory.FromJson(ReadOptional("window.json", out _canWriteWindow));
        Settings = AppSettings.FromJson(ReadOptional(AppSettings.FileName, out _canWriteSettings));
        ApplyPersistedVolume();
        Shell.Capture.FolderPath = StillFrameCapture.ResolveFolder(Settings.CaptureFolder);
        _seasonSkips = SeasonSkipStore.FromJson(ReadOptional(SeasonSkipStore.FileName, out _canWriteSkips));
        YouTubeList = YouTubeListStore.FromJson(ReadOptional("youtube-list.json", out _canWriteYouTubeList));
        RefreshSidebar();
    }

    private void ApplyPersistedVolume()
    {
        var level = Settings.Volume > 0 ? Settings.Volume : 1;
        _unmutedVolume = level;
        _muted = Settings.Muted;
        Engine.Volume = _muted ? 0 : level;
        SyncVolumeChrome();
    }

    private void RememberCaptureFolder(string path)
    {
        var check = PathValidator.ValidateLocalFilePath(path);
        if (!check.Success || check.FullPath is null)
        {
            return;
        }

        Shell.Capture.FolderPath = check.FullPath;
        Settings.SetCaptureFolder(check.FullPath);
        Persist();
    }

    private void Persist()
    {
        if (_canWriteResume)
        {
            SessionFiles.TryWrite(DataDirectory, "resume.json", Resume.ToJson());
        }

        if (_canWriteRecent)
        {
            SessionFiles.TryWrite(DataDirectory, "recent.json", Recent.ToJson());
        }

        if (_canWriteRecentSeries)
        {
            SessionFiles.TryWrite(DataDirectory, "recent-series.json", RecentSeries.ToJson());
        }

        if (_canWriteWindow)
        {
            SessionFiles.TryWrite(DataDirectory, "window.json", Window.ToJson());
        }

        if (_canWriteSettings
            && SessionFiles.TryWrite(DataDirectory, AppSettings.FileName, Settings.ToJson()))
        {
            _volumeDueAt = null;
        }

        if (_canWriteSkips)
        {
            SessionFiles.TryWrite(DataDirectory, SeasonSkipStore.FileName, _seasonSkips.ToJson());
        }

        PersistYouTubeList();
    }

    private void PersistYouTubeList()
    {
        if (_canWriteYouTubeList)
        {
            SessionFiles.TryWrite(DataDirectory, "youtube-list.json", YouTubeList.ToJson());
        }
    }

    private string? ReadOptional(string name, out bool canWrite)
    {
        var read = SessionFiles.TryRead(Path.Combine(DataDirectory, name));
        canWrite = read.Readable;
        return read.Text;
    }
}
