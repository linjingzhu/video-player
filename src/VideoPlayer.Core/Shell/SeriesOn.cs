namespace VideoPlayer.Core.Shell;

/// <summary>
/// Main-shell chrome adapted from the installed SeriesOnPlayer skin.
/// Windowed controls span the bottom edge; fullscreen controls float over video.
/// </summary>
public static class SeriesOn
{
    public const string Background = "#1E1E1E";
    public const string Elevated = "#2B2B2D";
    public const string Panel = "#323234";
    public const string Border = "#19191A";
    public const double BorderOpacity = 1;
    public const string Text = "#FFFFFF";
    public const string Secondary = "#98989D";
    public const string Accent = "#D1D1D6";
    public const string OnAccent = "#1C1C1E";
    public const string Thumb = Accent;
    public const string HoverWhite = "#14FFFFFF";
    public const string ChromeFill = Elevated;
    public const bool ChromeIsSolid = true;
    public const bool ChromeHasBlur = false;
    public const bool ChromeHasWhiteOverlay = false;
    public const string Divider = Border;
    public const double DividerOpacity = 1;

    public const string FontFamily = SkinA.FontFamily;
    public const string FontFallback = SkinA.FontFallback;
    public const int HeaderTitleSize = 15;
    public const int HeaderTitleWeight = 600;
    public const int BodySize = SkinA.BodySize;
    public const int BodyWeight = SkinA.BodyWeight;
    public const int MetaSize = SkinA.MetaSize;
    public const int MetaWeight = SkinA.MetaWeight;

    public static readonly int[] SpacingScale = SkinA.SpacingScale;
    public const int SpacingMin = SkinA.SpacingMin;
    public const int SpacingMax = SkinA.SpacingMax;
    public const int RadiusControl = SkinA.RadiusControl;
    public const int RadiusPanel = SkinA.RadiusPanel;
    /// <summary>Outer corner of the player window: the floating playlist panel's radius, so the two read as one set.</summary>
    public const int RadiusWindow = 8;
    public const int HeaderHeightPx = 36;
    public const int TransportHeightPx = 52;
    public const int TransportSeparatorPx = 1;
    public const int VolumeSliderWidthPx = 88;
    public const int SidebarRailWidthPx = SkinA.SidebarRailWidthPx;
    public const int ButtonPadding = 8;
    public const int IoMarkSizePx = 2;

    public const bool TitleIsAccent = true;
    public const bool VolumeFillIsAccent = true;
    public const bool TimecodeIsAccent = true;
    public const bool VolumeThumbIsRound = false;
    public const bool PlayTriangleIsWhite = true;
    public const bool StopButtonExists = true;
    public const bool HasClear = false;
    public const bool ClearIsTextLabel = false;
    public const bool ClearUsesEjectIcon = false;
    public const bool ClearImmediatelyRightOfStop = false;
    public const bool ClearNeverMarksComplete = true;
    public const bool ClearSavesCurrentPosition = true;
    public const bool ClearAppliesToUrl = true;
    public const bool SkipPlusMinusOnTransport = false;
    public const bool JumpSecondsOnTransport = false;
    public const bool HorizontalVolumeSlider = true;
    public const bool VerticalVolumePopover = false;
    public const bool HasFileViewMenuBar = false;
    public const bool QuickMenuIsView = false;
    public const bool FileCommandsInHamburger = true;
    public const bool FileCommandsInQuickMenu = true;
    public const bool HamburgerIsView = true;
    public const bool CaptionsOnBar = false;
    public const bool FullscreenOnBar = false;
    public const bool EnterTogglesFullscreen = true;
    public const bool F11TogglesFullscreen = true;
    public const bool FullscreenTransportIsOverlay = true;
    public const double FullscreenTransportOpacity = 0.80;
    public const int FullscreenTransportInsetPx = 12;
    public const int FullscreenTransportRadiusPx = 8;
    /// <summary>The width of the floating controller (<see cref="FloatingTransport"/>).</summary>
    public const int FloatingTransportWidthPx = 550;
    public const int DockedVolumeWidthPx = 60;
    public const int FloatingVolumeWidthPx = 40;
    public const int FloatingPlaylistWidthPx = 314;
    /// <summary>One factor for the size of the player chrome (header, controller, quick menu, playlist, sheets). 1.0 means no enlargement: the chrome is drawn at the design sizes above.</summary>
    public const double UiScale = 1.0;

    /// <summary>Screen pixels per design unit of the chrome on a screen of 150% or more: its size on a 150% screen.</summary>
    public const double ChromePixelScale = 1.5;

    /// <summary>The same below 150%, where the 150% size looks too large.</summary>
    public const double LowChromePixelScale = 1.25;

    public static double ChromePixelsFor(double monitorScale) => monitorScale < 1.5 ? LowChromePixelScale : ChromePixelScale;
    public const int FullscreenIdleHideSeconds = 3;
    public const bool StageDoubleClickTogglesFullscreen = true;
    public const bool TransportDoubleClickTogglesFullscreen = false;
    public const bool MenuDoubleClickTogglesFullscreen = false;
    public const bool StageRightClickOpensExistingMenu = true;
    public const bool TransportRightClickOpensStageMenu = false;
    public const bool MenuRightClickOpensStageMenu = false;
    public const bool IoMarksAreSquares = true;
    public const bool HasWindowControls = true;
    public const bool HasCastIcon = false;
    public const bool HasHdrIcon = false;
    public const bool HasEjectIcon = false;
    public const bool HasBrandWordmark = false;
    public const bool HasMenuPipe = false;
}
