using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;

namespace VideoPlayer.App;

/// <summary>Series progress labels and Material icons share the existing progress-state strings.</summary>
public sealed class SkinCProgressBrushConverter : IValueConverter
{

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var text = value as string ?? string.Empty;
        if (parameter is "Icon")
        {
            var icon = text.StartsWith('▶') ? "PlayArrow" : text == "✓" ? "Check" : "Remove";
            return Application.Current.FindResource($"Material.{icon}");
        }

        if (parameter is "Label")
        {
            return text.StartsWith('▶') ? text[1..].Trim() : string.Empty;
        }

        return Tokens.Brush("SkinATextBrush");
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => Binding.DoNothing;

    private static SolidColorBrush Freeze(string hex)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)!);
        brush.Freeze();
        return brush;
    }
}
