namespace VideoPlayer.Core.Shell;

/// <summary>
/// The size of the player window for a video: as wide as the picture at the window's height, so no black bars stand beside it.
/// All sizes are of the window; <c>frame</c> is what the window has around the picture on both sides together.
/// </summary>
public static class WindowFit
{
    /// <summary>The least window width while a video is open: the floating controller and its gap on each side.</summary>
    public const double MinVideoWidth = SeriesOn.FloatingTransportWidthPx + (SeriesOn.FullscreenTransportInsetPx * 2);

    /// <param name="aspect">Picture width divided by height.</param>
    /// <param name="height">The height the person chose; it is kept unless the width then leaves the allowed range.</param>
    public static (double Width, double Height) Size(double aspect, double height, double frame, double minWidth, double minHeight, double maxWidth, double maxHeight)
    {
        height = Math.Clamp(height, minHeight, Math.Max(minHeight, maxHeight));
        var width = WidthFor(height, aspect, frame);
        if (width < minWidth || width > maxWidth)
        {
            // A tall picture makes the window taller, a very wide one makes it lower; what the screen or the minimum does not allow leaves bars.
            width = Math.Clamp(width, minWidth, Math.Max(minWidth, maxWidth));
            height = Math.Clamp(HeightFor(width, aspect, frame), minHeight, Math.Max(minHeight, maxHeight));
        }

        return (width, height);
    }

    /// <summary>Keeps the picture's shape while an edge or corner is dragged. The opposite edge stays where it is.</summary>
    public static SizingRect Drag(SizingRect rect, SizingEdge edge, double aspect, double frame, double minWidth, double minHeight)
    {
        var width = edge is SizingEdge.Top or SizingEdge.Bottom ? WidthFor(rect.Height, aspect, frame) : rect.Width;
        width = Math.Max(width, Math.Max(minWidth, WidthFor(minHeight, aspect, frame)));
        var height = HeightFor(width, aspect, frame);

        var fromLeft = edge is SizingEdge.Left or SizingEdge.TopLeft or SizingEdge.BottomLeft;
        var fromTop = edge is SizingEdge.Top or SizingEdge.TopLeft or SizingEdge.TopRight;
        var w = (int)Math.Round(width);
        var h = (int)Math.Round(height);
        return new SizingRect(
            fromLeft ? rect.Right - w : rect.Left,
            fromTop ? rect.Bottom - h : rect.Top,
            fromLeft ? rect.Right : rect.Left + w,
            fromTop ? rect.Bottom : rect.Top + h);
    }

    /// <summary>Where the window's left or top edge goes when its size changes: around the same middle, inside the screen's work area.</summary>
    public static double Place(double start, double oldLength, double newLength, double areaStart, double areaEnd)
        => Math.Max(areaStart, Math.Min(start + ((oldLength - newLength) / 2), areaEnd - newLength));

    private static double WidthFor(double height, double aspect, double frame) => ((height - frame) * aspect) + frame;

    private static double HeightFor(double width, double aspect, double frame) => ((width - frame) / aspect) + frame;
}

/// <summary>The edge being dragged, with the numbers Windows gives it in WM_SIZING.</summary>
public enum SizingEdge
{
    Left = 1,
    Right = 2,
    Top = 3,
    TopLeft = 4,
    TopRight = 5,
    Bottom = 6,
    BottomLeft = 7,
    BottomRight = 8
}

public readonly record struct SizingRect(int Left, int Top, int Right, int Bottom)
{
    public int Width => Right - Left;
    public int Height => Bottom - Top;
}
