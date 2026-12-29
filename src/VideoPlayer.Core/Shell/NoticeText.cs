namespace VideoPlayer.Core.Shell;

/// <summary>The short lines over the picture: how long one stays, and when its words are news to somebody who hears them.</summary>
public static class NoticeText
{
    /// <summary>Seconds to read a notice in: about eight characters a second.</summary>
    public static double ReadingSeconds(string text) => Math.Clamp(text.Length / 8.0, 4, 10);

    /// <summary>The same sentence with another count, size or percentage in it, as a running job writes it.</summary>
    public static bool SameWording(string before, string after)
        => before.Where(char.IsLetter).SequenceEqual(after.Where(char.IsLetter));
}
