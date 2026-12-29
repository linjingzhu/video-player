namespace VideoPlayer.Core.Playback;

/// <summary>
/// One global fit value. 맞춤 keeps the picture inside the frame.
/// 짧은 면 맞춤 scales the picture until its shorter side meets the frame and keeps the ratio (the longer side is cropped).
/// 채우기 stretches to fill the frame, ratio ignored. Stored on the existing AppData window record.
/// </summary>
public static class FitModes
{
    public const string Contain = "contain";
    public const string Cover = "cover";
    public const string Crop = "crop";
    public const string MenuHeader = "화면 맞춤";
    public const string ContainLabel = "전체 보이게";
    public const string CropLabel = "짧은 면 맞춤";
    public const string CoverLabel = "채우기";

    /// <summary>What a menu row says: the name alone does not tell what happens to the picture.</summary>
    public const string ContainChoice = ContainLabel + " (영상 전체)";
    public const string CropChoice = CropLabel + " (비율 유지)";
    public const string CoverChoice = CoverLabel + " (화면 가득)";

    public static string Normalize(string? mode)
        => string.Equals(mode, Cover, StringComparison.OrdinalIgnoreCase) ? Cover
            : string.Equals(mode, Crop, StringComparison.OrdinalIgnoreCase) ? Crop
            : Contain;

    public static bool IsCover(string? mode) => Normalize(mode) == Cover;
}
