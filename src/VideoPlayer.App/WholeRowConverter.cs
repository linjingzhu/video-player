using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace VideoPlayer.App;

/// <summary>
/// WPF gives the keyboard to one cell of a table row and draws its ring around that cell. This is the margin that takes the ring out to
/// the edges of the whole row, so that it looks as in the playlist.
/// </summary>
public sealed class WholeRowConverter : IMultiValueConverter
{
    /// <param name="values">The cell with the ring, and the width of the list as far as it can be seen: a row reaches a little beyond it.</param>
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        if (values[0] is not DataGridCell cell || DataGridRow.GetRowContainingElement(cell) is not { } row)
        {
            return new Thickness();
        }

        var at = cell.TranslatePoint(new Point(), row);
        var width = values[1] is double seen and > 0 ? Math.Min(row.ActualWidth, seen) : row.ActualWidth;
        return new Thickness(-at.X, -at.Y, at.X + cell.ActualWidth - width, at.Y + cell.ActualHeight - row.ActualHeight);
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
