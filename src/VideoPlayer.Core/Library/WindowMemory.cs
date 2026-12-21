using System.Text.Json;

namespace VideoPlayer.Core.Library;

public sealed record WindowBounds(double X, double Y, double Width, double Height)
{
    public static WindowBounds Default { get; } = new(80, 80, 1280, 800);

    public WindowBounds Sanitize()
    {
        var width = Width is > 400 and < 10000 ? Width : Default.Width;
        var height = Height is > 300 and < 10000 ? Height : Default.Height;
        var x = double.IsFinite(X) && X is > -5000 and < 20000 ? X : Default.X;
        var y = double.IsFinite(Y) && Y is > -5000 and < 20000 ? Y : Default.Y;
        return new WindowBounds(x, y, width, height);
    }
}

public sealed class WindowMemory
{
    public WindowBounds Bounds { get; private set; } = WindowBounds.Default;
    public bool AlwaysOnTop { get; set; }
    public string FitMode { get; set; } = "contain";

    public void Remember(WindowBounds bounds) => Bounds = bounds.Sanitize();

    public string ToJson() => JsonSerializer.Serialize(new WindowStateDto(Bounds, AlwaysOnTop, FitMode), JsonOptions);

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

            memory.AlwaysOnTop = dto?.AlwaysOnTop ?? false;
            memory.FitMode = VideoPlayer.Core.Playback.FitModes.Normalize(dto?.FitMode);
        }
        catch (JsonException)
        {
            return memory;
        }

        return memory;
    }

    private sealed record WindowStateDto(WindowBounds? Bounds, bool AlwaysOnTop, string? FitMode);

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true
    };
}
