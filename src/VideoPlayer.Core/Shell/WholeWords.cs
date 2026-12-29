namespace VideoPlayer.Core.Shell;

/// <summary>
/// Breaks a text into lines at its spaces. WPF also breaks between any two Hangul syllables, which tears the last word of a line apart.
/// </summary>
public static class WholeWords
{
    /// <param name="measure">How wide a piece of the text is drawn, in the unit of <paramref name="width"/>.</param>
    public static string Break(string text, double width, Func<string, double> measure)
    {
        // Most notices are one short line, and the text of a running job changes with every percent.
        if (!(width > 0) || double.IsInfinity(width) || (!text.Contains('\n') && measure(text) <= width))
        {
            return text;
        }

        var lines = new List<string>();
        foreach (var paragraph in text.Split('\n'))
        {
            var line = "";
            foreach (var word in paragraph.Split(' '))
            {
                var longer = line.Length == 0 ? word : $"{line} {word}";
                if (line.Length > 0 && measure(longer) > width)
                {
                    lines.Add(line);
                    line = word;
                }
                else
                {
                    line = longer;
                }
            }

            lines.Add(line);
        }

        return string.Join('\n', lines);
    }
}
