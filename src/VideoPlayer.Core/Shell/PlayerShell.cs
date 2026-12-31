using VideoPlayer.Core.Capture;
using VideoPlayer.Core.Clip;
using VideoPlayer.Core.Playback;
using VideoPlayer.Core.Subtitles;

namespace VideoPlayer.Core.Shell;

/// <summary>SeriesOn main shell. Series C page and next-episode end CTA stay.</summary>
public sealed class PlayerShell
{
    public string Title { get; init; } = UiCopy.AppTitle;
    public IReadOnlyList<string> Menus { get; init; } = UiCopy.MainMenus;
    public string MenuSeparator { get; } = UiCopy.MenuSeparator;
    public HeaderChrome Header { get; } = new();
    public ShellScreen Screen { get; set; } = ShellScreen.Main;
    public SidebarState Sidebar { get; } = new();
    public TransportState Transport { get; } = new();
    public StatusBarState Status { get; } = new();
    public FullscreenChrome Fullscreen { get; } = new();
    public SeriesPanelState Series { get; } = new();
    public FileOnlyFeatureState FileOnly { get; } = new();
    public NextEpisodeChrome NextEpisode { get; } = new();
    public OverlayTimeState OverlayClock { get; } = new();
    public CaptureSheetState Capture { get; } = new();
    public CaptureBannerState CaptureBanner { get; } = new();
    public SubtitleSheetState Subtitles { get; } = new();
    public ClipSheetState Clip { get; } = new();
    public ClipBannerState ClipBanner { get; } = new();
    public VolumeChrome Volume { get; } = new();
    public HdrChrome Hdr { get; } = new();
    public PlayToChrome PlayTo { get; } = new();
    public JumpSecondsSheetState Jump { get; } = new();
    public string OverlaySkip { get; set; } = "";
    public string OsdSkipBackLabel { get; set; } = UiCopy.SkipBack;
    public string OsdSkipForwardLabel { get; set; } = UiCopy.SkipForward;
    public bool HasCast { get; } = false;
    public bool HasMiracast { get; } = false;
    public string OverlayTime { get; set; } = "00:00:00 / 00:00:00";
    public string OverlaySubtitle { get; set; } = "";
    public string OverlaySecondarySubtitle { get; set; } = "";
    public bool IsPaused { get; set; } = true;
    public bool ChromeVisible { get; set; } = true;
    /// <summary>With media loaded the controls lie over the picture and hide while it plays, in a window as in fullscreen.</summary>
    public bool ControlsOverPicture => Screen is ShellScreen.Main or ShellScreen.Fullscreen && !StageEmpty;
    /// <summary>Windowed with media loaded: the title bar floats, and the controls are the compact controller. In fullscreen they are the whole bar.</summary>
    public bool IsImmersive => Screen == ShellScreen.Main && !StageEmpty;
    /// <summary>The 재생목록 panel can be opened everywhere except fullscreen (windowed playback shows it beside the picture).</summary>
    public bool SidebarAvailable => Screen != ShellScreen.Fullscreen;
    public bool CenterPlayIcon { get; } = false;
    public bool StageEmpty { get; set; } = true;
    public bool StageRightClickOpensExistingMenu { get; } = SeriesOn.StageRightClickOpensExistingMenu;
    public bool VideoFullWidth { get; } = true;
    public bool VideoFullBleed { get; } = true;
    public bool NoLetterboxChrome { get; } = true;
    public bool HasCookieAuthUi { get; } = false;
    public bool HasDrmUi { get; } = false;
    public bool HasPaidUnlockUi { get; } = false;
    public bool HasHeaderUi { get; } = true;
    public bool HasSaveAsSheet { get; } = false;
    public bool SaveAsUsesOsDialog { get; } = true;

    public static PlayerShell Boot() => new();

    public void EnterFullscreen()
    {
        Screen = ShellScreen.Fullscreen;
        Fullscreen.Visible = true;
        ChromeVisible = true;
    }

    public void ExitFullscreen()
    {
        Screen = ShellScreen.Main;
        ChromeVisible = true;
    }

    public void ShowSeries() => Screen = ShellScreen.Series;
}

public static class ShellLayout
{
    public const int SidebarRailWidthPx = 0;
    public const int SidebarOpenPanelWidthPx = 280;
    public const int HeaderHeightPx = SeriesOn.HeaderHeightPx;
    public const int TransportHeightPx = SeriesOn.TransportHeightPx;
    public const int TransportSeparatorPx = SeriesOn.TransportSeparatorPx;

    public static IReadOnlyList<TransportControl> TransportOrder { get; } =
    [
        TransportControl.Rewind,
        TransportControl.PlayPause,
        TransportControl.Stop,
        TransportControl.FastForward,
        TransportControl.Seek,
        TransportControl.Volume,
        TransportControl.Time,
        TransportControl.Hamburger
    ];
}

public enum TransportControl
{
    PreviousEpisode,
    SkipBack,
    Rewind,
    PlayPause,
    Stop,
    Clear,
    FastForward,
    SkipForward,
    NextEpisode,
    Seek,
    Volume,
    Speed,
    Time,
    Captions,
    Fullscreen,
    Hamburger
}

public sealed class HeaderChrome
{
    public string Title { get; } = UiCopy.AppTitle;
    public string QuickMenuLabel { get; } = UiCopy.QuickMenu;
    public bool QuickMenuIsView { get; } = false;
    public bool HasWindowControls { get; } = true;
    public bool HasFileViewMenuBar { get; } = false;
    public bool FileCommandsInHamburger { get; } = true;
    public bool FileCommandsInQuickMenu { get; } = true;
    public bool HamburgerIsView { get; } = true;
    public bool HasMenuPipe { get; } = false;
    public bool ChromeIsSolid { get; } = true;
    public int HeightPx { get; } = ShellLayout.HeaderHeightPx;
}

public sealed class SidebarState
{
    public string Title { get; } = UiCopy.SidebarTitle;
    public int RailWidthPx { get; } = ShellLayout.SidebarRailWidthPx;
    public int OpenPanelWidthPx { get; } = ShellLayout.SidebarOpenPanelWidthPx;
    public bool Open { get; set; }
    public SidebarResumeItem? Resume { get; set; }
    public List<SidebarSeriesItem> RecentSeries { get; } = [];

    public int ContentWidthPx => Open ? OpenPanelWidthPx : 0;
}

public sealed record SidebarResumeItem(string Label, string Path, long Size);

public sealed record SidebarSeriesItem(string Title, string FolderPath);

public sealed class TransportState
{
    public IReadOnlyList<TransportControl> Order { get; } = ShellLayout.TransportOrder;
    public string SkipBackLabel { get; set; } = UiCopy.SkipBack;
    public string SkipForwardLabel { get; set; } = UiCopy.SkipForward;
    public string PreviousIcon { get; } = UiCopy.PreviousEpisodeIcon;
    public string NextIcon { get; } = UiCopy.NextEpisodeIcon;
    public bool NextEpisodeTextOnBar { get; } = false;
    public bool NextEpisodeIconOnly { get; } = true;
    public bool PreviousOnBar { get; } = false;
    public bool NextOnBar { get; } = false;
    public bool SpeedOnBar { get; } = false;
    public bool TimeOnBar { get; } = true;
    public bool CaptionsOnBar { get; } = false;
    public bool FullscreenOnBar { get; } = false;
    public bool HasStop { get; } = true;
    public bool HasClear { get; } = false;
    public string ClearLabel { get; } = UiCopy.Clear;
    public bool ClearIsTextLabel { get; } = false;
    public bool ClearImmediatelyRightOfStop { get; } = false;
    public bool ClearNeverMarksComplete { get; } = true;
    public bool ClearAppliesToUrl { get; } = true;
    public bool HasRecordButton { get; } = false;
    public bool HasCastIcon { get; } = false;
    public bool HasHdrIcon { get; } = false;
    public bool HasHdrBadge { get; } = false;
    public bool HasEjectIcon { get; } = false;
    public bool HorizontalVolumeSlider { get; } = true;
    public bool HasPrevious { get; set; }
    public bool HasNext { get; set; }
    public double Position { get; set; }
    public double Duration { get; set; }
    public double Volume { get; set; } = 1.0;
    public double Speed { get; set; } = 1.0;
    public bool CaptionsOn { get; set; } = true;

    public string PositionText => Format(Position);
    public string DurationText => Format(Duration);

    /// <summary>The time on the bar for any place in the video: where it is, or where the seek bar is being dragged to.</summary>
    public string ReadoutAt(double seconds) => $"{Format(seconds)} / {DurationText}";

    public string SpeedText => Playback.PlaybackSpeed.Format(Speed);

    public static string Format(double seconds)
    {
        if (double.IsNaN(seconds) || seconds < 0)
        {
            seconds = 0;
        }

        var span = TimeSpan.FromSeconds(seconds);
        return span.ToString(@"hh\:mm\:ss");
    }
}

public sealed class OverlayTimeState
{
    public bool AboveTransport { get; } = false;
    public OverlayAnchor Anchor { get; } = OverlayAnchor.BottomLeft;
    public bool OnTransport { get; } = true;
}

public enum OverlayAnchor
{
    BottomLeft,
    BottomCenter,
    BottomRight
}

public sealed class StatusBarState
{
    public string Text { get; set; } = "";
    public bool FailureOnly { get; } = true;
    public bool DashedSlot { get; } = true;
    public bool HideWhenIdle { get; } = true;
    public bool Visible => !string.IsNullOrWhiteSpace(Text);

    /// <summary>Long enough to read the longest of them.</summary>
    public static readonly TimeSpan ReadingTime = TimeSpan.FromSeconds(8);

    private DateTimeOffset _since;
    private bool _pictureLost;

    public void Clear() => Text = "";

    /// <param name="pictureLost">Nothing plays any more because of this: the text stays until something is opened, it is the only thing that says why.</param>
    public void Fail(string message, bool pictureLost = false)
    {
        Text = string.IsNullOrWhiteSpace(message) ? "" : message.Trim();
        _since = DateTimeOffset.UtcNow;
        _pictureLost = pictureLost;
    }

    /// <summary>The notice cannot be seen now (another app is in front): its reading time starts again.</summary>
    public void Hold(DateTimeOffset now) => _since = now;

    /// <summary>Over a picture that goes on playing a notice is read once and is in the way after that.</summary>
    public void Expire(DateTimeOffset now)
    {
        if (!_pictureLost && now - _since >= ReadingTime)
        {
            Clear();
        }
    }
}

public sealed class FullscreenChrome
{
    public string Title { get; set; } = UiCopy.AppTitle;
    public string NextEpisodeLabel { get; } = UiCopy.NextEpisode;
    public bool Visible { get; set; } = true;
    public bool AlwaysOnTopPin { get; } = false;
    public bool CenterPlayIcon { get; } = false;
    public bool NextEpisodeTextOnBar { get; } = false;
    public bool EndCtaIsOverlay { get; } = true;
    public bool TransportIsFloatingOverlay { get; } = true;
    public double TransportOverlayOpacity { get; } = SeriesOn.FullscreenTransportOpacity;
    public int TransportInsetPx { get; } = SeriesOn.FullscreenTransportInsetPx;
    public int TransportRadiusPx { get; } = SeriesOn.FullscreenTransportRadiusPx;
    public IReadOnlyList<string> ToggleKeys { get; } = ["Enter", "F11"];
    public int IdleHideSeconds { get; } = SeriesOn.FullscreenIdleHideSeconds;
    public bool StageDoubleClickToggles { get; } = SeriesOn.StageDoubleClickTogglesFullscreen;
    public bool TransportDoubleClickToggles { get; } = SeriesOn.TransportDoubleClickTogglesFullscreen;
    public bool MenuDoubleClickToggles { get; } = SeriesOn.MenuDoubleClickTogglesFullscreen;
}

public sealed class NextEpisodeChrome
{
    public bool ShowCta { get; set; }
    public bool AutoNextPending { get; set; }
    public bool OverlayOnly { get; } = true;
    public bool EndRegionOnly { get; } = true;
    public bool OnTransport { get; } = false;
    public OverlayAnchor Anchor { get; } = OverlayAnchor.BottomRight;
    /// <summary>다음 화, or 다음 영상 in the YouTube list.</summary>
    public string Name { get; set; } = UiCopy.NextEpisode;
    public string Label { get; set; } = UiCopy.NextEpisode;
    public string SpokenName { get; set; } = UiCopy.NextEpisode;
    public string CancelLabel { get; } = UiCopy.NextEpisodeCancel;
}

public sealed class SeriesPanelState
{
    public string OpenFolderLabel { get; } = UiCopy.OpenFolder;
    public string BackLabel { get; } = UiCopy.Back;
    public bool PlaylistButton { get; } = false;
    public bool Enabled { get; set; } = true;
    public SeriesDrillLevel Level { get; set; } = SeriesDrillLevel.Shows;
    public string Heading { get; set; } = "";
    public List<SeriesListItem> Items { get; set; } = [];
}

public sealed record SeriesListItem(
    string Episode,
    string Title,
    string Progress,
    string? Path,
    long Size,
    string Kind)
{
    /// <summary>What a screen reader says for a row that has no name of its own; the record's own text has the path and the size in it.</summary>
    public override string ToString() => $"{Episode} {Title}";
}
