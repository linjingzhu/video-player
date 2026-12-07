namespace VideoPlayer.Core.Shell;

/// <summary>
/// macOS dark main-shell chrome. Title bar and transport are #1C1C1E.
/// The page is black. Accent #0A84FF is volume fill and timecode.
/// The title stays white and centered. The transport is a radius-12 capsule
/// inset from the edges in windowed mode and fullscreen.
/// </summary>
public static class SeriesOn
{
    public const string Background = "#000000";
    public const string Elevated = "#1C1C1E";
    public const string Panel = Elevated;
    public const string Border = "#3A3A3C";
    public const double BorderOpacity = 1;
    public const string Text = "#FFFFFF";
    public const string Secondary = "#8E8E93";
    public const string Accent = "#0A84FF";
    public const string OnAccent = "#FFFFFF";
    public const string Thumb = Accent;
    public const string HoverWhite = "#14FFFFFF";
    public const string ChromeFill = "#1C1C1E";
    public const bool ChromeIsSolid = true;
    public const bool ChromeHasBlur = false;
    public const bool ChromeHasWhiteOverlay = false;
    public const string Divider = "#3A3A3C";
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
    public const int RadiusWindow = 0;
    public const int HeaderHeightPx = 36;
    public const int TransportHeightPx = SkinA.TransportHeightPx;
    public const int TransportSeparatorPx = 1;
    public const int VolumeSliderWidthPx = 88;
    public const int SidebarRailWidthPx = SkinA.SidebarRailWidthPx;
    public const int ButtonPadding = 8;
    public const int IoMarkSizePx = 2;

    public const bool TitleIsAccent = false;
    public const bool VolumeFillIsAccent = true;
    public const bool TimecodeIsAccent = true;
    public const bool VolumeThumbIsRound = true;
    public const bool PlayTriangleIsWhite = true;
    public const bool StopButtonExists = true;
    public const bool HasClear = true;
    public const bool ClearIsTextLabel = true;
    public const bool ClearUsesEjectIcon = false;
    public const bool ClearImmediatelyRightOfStop = true;
    public const bool ClearNeverMarksComplete = true;
    public const bool ClearSavesCurrentPosition = true;
    public const bool ClearAppliesToUrl = true;
    public const bool SkipPlusMinusOnTransport = false;
    public const bool JumpSecondsOnTransport = false;
    public const bool HorizontalVolumeSlider = true;
    public const bool VerticalVolumePopover = false;
    public const bool HasFileViewMenuBar = false;
    public const bool QuickMenuIsView = true;
    public const bool FileCommandsInHamburger = true;
    public const bool FileCommandsInQuickMenu = true;
    public const bool HamburgerIsView = true;
    public const bool CaptionsOnBar = false;
    public const bool FullscreenOnBar = false;
    public const bool EnterTogglesFullscreen = true;
    public const bool F11TogglesFullscreen = true;
    public const bool FullscreenTransportIsOverlay = true;
    public const bool WindowedTransportIsDocked = true;
    public const double FullscreenTransportOpacity = 0.80;
    public const int FullscreenTransportInsetPx = 16;
    public const int FullscreenTransportRadiusPx = 12;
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
