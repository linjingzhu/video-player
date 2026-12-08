namespace VideoPlayer.Core.Shell;

/// <summary>
/// Shared dark chrome for sheets, skip capsule, and subtitle sheet.
/// Segoe UI stands in for SF Pro. Title 15 semibold, body 13, meta 11.
/// Page is black. Sheets and elevated chrome are #1C1C1E. Accent follows the main player.
/// Buttons use a 6px radius. Sheets use a 10px radius. Spacing is an 8pt grid.
/// </summary>
public static class SkinA
{
    public const string Background = "#000000";
    public const string Elevated = "#1C1C1E";
    public const string Panel = Elevated;
    public const string Border = "#3A3A3C";
    public const double BorderOpacity = 1;
    public const string Text = "#FFFFFF";
    public const string Secondary = "#8E8E93";
    public const string Accent = SeriesOn.Accent;
    public const string PlayTriangle = "#FFFFFF";
    public const string OnAccent = SeriesOn.OnAccent;
    public const string Thumb = "#FFFFFF";
    public const string HoverWhite = "#14FFFFFF";

    public const string FontFamily = "Segoe UI";
    public const string FontFallback = "Segoe UI";
    public const int TitleSize = 15;
    public const int TitleWeight = 600;
    public const int BodySize = 13;
    public const int BodyWeight = 400;
    public const int MetaSize = 11;
    public const int MetaWeight = 400;

    public const string ChromeFill = "#1C1C1E";
    public const int ChromeBlurRadius = 0;
    public const bool ChromeIsBlurPlusWhite = false;
    public const bool ChromeIsSolid = true;
    public const int HairlineThicknessPx = 1;
    public const int ButtonPadding = 8;
    public const int IoTickSizePx = 2;
    public const bool IoTicksAreSquares = true;
    public const bool IoTicksAreEllipses = false;
    public const bool NoMenuPipeSeparator = true;
    public const bool NoWireframeWindowTitle = true;
    public const bool NoMockCaptionSentences = true;

    public const int RadiusControl = 6;
    public const int RadiusPanel = 10;
    public const int RadiusWindow = 10;
    public const int RadiusPill = RadiusControl;
    public static readonly int[] SpacingScale = [8, 16, 24, 32];
    public const int SpacingMin = 8;
    public const int SpacingMax = 32;
    public const int TransportHeightPx = 40;
    public const int SidebarRailWidthPx = ShellLayout.SidebarRailWidthPx;

    public const bool VideoIsFullBleed = true;
    public const bool NoLetterboxChrome = true;
    public const bool AccentOnTracksOnly = true;
    public const bool AccentIsWhite = false;
    public const bool WhiteThumbs = true;
    public const bool SquareThumbs = true;
    public const bool NoRoundThumbs = false;
    public const bool BorderlessIcons = true;
    public const bool CircularIconHover = false;
    public const bool HoverIsCircularEightPercent = false;
    public const bool HoverIsEightPercentWhite = true;
    public const bool PlayIsCircularCapsule = false;
    public const bool PlayTriangleIsOnlyRed = false;
    public const bool CtaIsCapsuleOverlay = true;
    public const bool FailureIsBannerSlot = true;
    public const bool NoBlueAccent = true;
    public const bool NoBlueThumbs = true;
    public const bool NoGlow = true;
    public const bool NoBoxyButtons = true;
    public const bool NoEmoji = true;
    public const bool CapsuleHasHairline = true;
}
