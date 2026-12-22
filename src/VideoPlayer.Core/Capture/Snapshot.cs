using System.Globalization;

namespace VideoPlayer.Core.Capture;

/// <summary>The controller's 스크린샷 button: one JPG of the picture on screen, in its own folder under Downloads.</summary>
public static class Snapshot
{
    public const string FolderName = "이어서 스크린샷";

    // A folder path, the time and " (2)" have to fit beside it in the 260 characters Windows allows.
    private const int MaxStemLength = 120;

    public static string FileName(string? videoName, DateTime now)
    {
        var stem = StillFrameCapture.SanitizeStem(videoName);
        if (stem.Length > MaxStemLength)
        {
            var end = char.IsHighSurrogate(stem[MaxStemLength - 1]) ? MaxStemLength - 1 : MaxStemLength;
            stem = stem[..end].TrimEnd();
        }

        return $"{stem}-{now.ToString("yyyy-MM-dd-HH-mm-ss", CultureInfo.InvariantCulture)}.jpg";
    }
}
