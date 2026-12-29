using System.Globalization;
using System.Windows.Data;
using VideoPlayer.Core.Series;

namespace VideoPlayer.App;

/// <summary>The 진행 cell of the series page in words: its check mark and its empty cell say nothing to a screen reader.</summary>
public sealed class SkinCProgressBrushConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        => PlaylistText.SpokenProgress(value as string ?? "-");

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => Binding.DoNothing;
}
