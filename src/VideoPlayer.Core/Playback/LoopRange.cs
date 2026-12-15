namespace VideoPlayer.Core.Playback;

/// <summary>
/// Repeat between the I and O marks. The seek band is the accent at 25% and hides
/// while the clip-save handles are on the bar.
/// </summary>
public static class LoopRange
{
    public const string ItemHeader = "구간 반복";
    public const string NeedsMarksHint = "시작(I)과 끝(O)을 먼저 표시하세요.";
    public const string Key = "L";
    public const double BandOpacity = 0.25;

    public static bool HasBothMarks(double? inMark, double? outMark)
        => inMark is double start
           && outMark is double end
           && double.IsFinite(start)
           && double.IsFinite(end);

    public static bool TrySpan(double? inMark, double? outMark, out double start, out double end)
    {
        start = 0;
        end = 0;
        if (!HasBothMarks(inMark, outMark))
        {
            return false;
        }

        start = Math.Min(inMark!.Value, outMark!.Value);
        end = Math.Max(inMark.Value, outMark.Value);
        return end - start > 0.001;
    }

    public static bool ShowBand(bool enabled, double? inMark, double? outMark, bool sheetHandlesVisible)
        => enabled && !sheetHandlesVisible && TrySpan(inMark, outMark, out _, out _);

    /// <summary>
    /// When the playhead has reached the out point, return the in point.
    /// Positions before the span keep playing until they hit the out point.
    /// </summary>
    public static double? RewindTarget(bool enabled, double position, double? inMark, double? outMark)
    {
        if (!enabled || !double.IsFinite(position) || !TrySpan(inMark, outMark, out var start, out var end))
        {
            return null;
        }

        if (position + 0.001 < end)
        {
            return null;
        }

        return start;
    }

    /// <summary>
    /// Whole-file repeat catches the end between playback ticks. The window
    /// grows with speed so 2.0x still lands inside a 250ms poll.
    /// </summary>
    public static bool ShouldRestartFile(bool enabled, bool paused, double position, double duration, double speed)
    {
        if (!enabled || paused || !double.IsFinite(position) || !double.IsFinite(duration) || duration <= 0)
        {
            return false;
        }

        var window = Math.Max(0.35, Math.Abs(speed) * 0.35);
        return position >= duration - window;
    }
}
