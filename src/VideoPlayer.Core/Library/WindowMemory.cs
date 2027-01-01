using System.Text.Json;
using VideoPlayer.Core.Shell;

namespace VideoPlayer.Core.Library;

public sealed record WindowBounds(double X, double Y, double Width, double Height)
{
    public static WindowBounds Default { get; } = new(80, 80, 1280, 720);

    public WindowBounds Sanitize()
    {
        var width = Width is > 400 and < 10000 ? Width : Default.Width;
        var height = Height is > 300 and < 10000 ? Height : Default.Height;
        var x = double.IsFinite(X) && X is > -5000 and < 20000 ? X : Default.X;
        var y = double.IsFinite(Y) && Y is > -5000 and < 20000 ? Y : Default.Y;
        return new WindowBounds(x, y, width, height);
    }

    /// <summary>
    /// The same window where a person can reach it: on a desktop that has lost the screen it was closed on, it would open out of sight.
    /// The desktop is the rectangle around every screen. A window whose title bar can still be grabbed stays where it is.
    /// </summary>
    public WindowBounds KeepOn(WindowBounds desktop)
    {
        const double reach = 120;
        var visible = X + Width >= desktop.X + reach && X <= desktop.X + desktop.Width - reach
            && Y >= desktop.Y - 20 && Y <= desktop.Y + desktop.Height - reach;
        return visible ? this : this with
        {
            X = desktop.X + Math.Max(0, (desktop.Width - Width) / 2),
            Y = desktop.Y + Math.Max(0, (desktop.Height - Height) / 2)
        };
    }

    /// <summary>The very first window: the default size in the middle of the screen, or as much of it as there is room for above the taskbar.</summary>
    public static WindowBounds FirstStart(WindowBounds work)
    {
        var width = Math.Min(Default.Width, work.Width);
        var height = Math.Min(Default.Height, work.Height);
        return new WindowBounds(work.X + ((work.Width - width) / 2), work.Y + ((work.Height - height) / 2), width, height);
    }

    /// <summary>
    /// A remembered window on the screen it opens on: never larger than the work area.
    /// On the screen and scale it was closed on it may hang over an edge, because the person left it there; on any other it is shown whole.
    /// So is one that was narrow for an upright video and has to grow to what the empty player needs.
    /// </summary>
    public WindowBounds FitTo(WindowBounds work, bool sameScreen, double minWidth = 0, double minHeight = 0)
    {
        var width = Math.Min(Math.Max(Width, minWidth), work.Width);
        var height = Math.Min(Math.Max(Height, minHeight), work.Height);
        return sameScreen && width == Width && height == Height
            ? this
            : new WindowBounds(
                WindowFit.Place(X, Width, width, work.X, work.X + work.Width),
                WindowFit.Place(Y, Height, height, work.Y, work.Y + work.Height),
                width,
                height);
    }

    /// <summary>The same window at another height: around the same middle, inside the work area.</summary>
    public WindowBounds WithHeight(double height, WindowBounds work)
        => height == Height ? this : this with { Y = WindowFit.Place(Y, Height, height, work.Y, work.Y + work.Height), Height = height };
}

public sealed class WindowMemory
{
    public WindowBounds Bounds { get; private set; } = WindowBounds.Default;

    /// <summary>The work area of the screen the bounds belong to. Null in a file written before it was kept, which counts as another screen.</summary>
    public WindowBounds? WorkArea { get; set; }

    public string FitMode { get; set; } = "contain";

    public void Remember(WindowBounds bounds) => Bounds = bounds.Sanitize();

    public string ToJson() => JsonSerializer.Serialize(new WindowStateDto(Bounds, FitMode, WorkArea), JsonOptions);

    public static WindowMemory FromJson(string? json)
    {
        var memory = new WindowMemory();
        if (string.IsNullOrWhiteSpace(json))
        {
            return memory;
        }

        try
        {
            var dto = JsonSerializer.Deserialize<WindowStateDto>(json, JsonOptions);
            if (dto?.Bounds is not null)
            {
                memory.Bounds = dto.Bounds.Sanitize();
            }

            memory.WorkArea = dto?.WorkArea;
            memory.FitMode = VideoPlayer.Core.Playback.FitModes.Normalize(dto?.FitMode);
        }
        catch (JsonException)
        {
            return memory;
        }

        return memory;
    }

    private sealed record WindowStateDto(WindowBounds? Bounds, string? FitMode, WindowBounds? WorkArea);

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true
    };
}
