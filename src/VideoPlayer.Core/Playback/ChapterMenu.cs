namespace VideoPlayer.Core.Playback;

public static class ChapterMenu
{
    public const string MenuHeader = "챕터";
    public const string EmptyLabel = "챕터 없음";

    public readonly record struct Entry(string Label, double? Start, bool Enabled);

    public static string Label(MediaChapter chapter, int index)
        => string.IsNullOrWhiteSpace(chapter.Title) ? $"챕터 {index + 1}" : chapter.Title.Trim();

    public static IReadOnlyList<Entry> Build(IReadOnlyList<MediaChapter>? chapters)
    {
        if (chapters is null || chapters.Count == 0)
        {
            return [new Entry(EmptyLabel, null, false)];
        }

        var entries = new List<Entry>(chapters.Count);
        for (var i = 0; i < chapters.Count; i++)
        {
            var chapter = chapters[i];
            entries.Add(new Entry(Label(chapter, i), chapter.Start, true));
        }

        return entries;
    }
}
