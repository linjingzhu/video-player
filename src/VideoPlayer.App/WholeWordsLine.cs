using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using VideoPlayer.Core.Shell;

namespace VideoPlayer.App;

/// <summary>Puts a sentence into a text block so that its lines end between words (<see cref="WholeWords"/>).</summary>
internal static class WholeWordsLine
{
    private static readonly DependencyProperty SentenceProperty = DependencyProperty.RegisterAttached("Sentence", typeof(string), typeof(WholeWordsLine));
    private static readonly DependencyProperty RoomProperty = DependencyProperty.RegisterAttached("Room", typeof(double), typeof(WholeWordsLine), new PropertyMetadata(double.NaN));

    /// <param name="room">The width the text block may take, in its own units.</param>
    public static void Show(TextBlock line, string sentence, double room)
    {
        if (Sentence(line) == sentence && room.Equals((double)line.GetValue(RoomProperty)))
        {
            return;
        }

        line.SetValue(SentenceProperty, sentence);
        line.SetValue(RoomProperty, room);
        // A screen reader reads the sentence, not its lines.
        AutomationProperties.SetName(line, sentence);
        line.Text = WholeWords.Break(sentence, room, piece => Width(line, piece));
    }

    /// <summary>What the line says, whatever its lines are.</summary>
    public static string Sentence(TextBlock line) => line.GetValue(SentenceProperty) as string ?? line.Text;

    private static double Width(TextBlock line, string piece)
        => new FormattedText(
            piece,
            CultureInfo.CurrentUICulture,
            line.FlowDirection,
            new Typeface(line.FontFamily, line.FontStyle, line.FontWeight, line.FontStretch),
            line.FontSize,
            line.Foreground,
            VisualTreeHelper.GetDpi(line).PixelsPerDip).WidthIncludingTrailingWhitespace;
}
