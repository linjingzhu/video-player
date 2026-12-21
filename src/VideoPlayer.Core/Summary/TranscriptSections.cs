using VideoPlayer.Core.Transcripts;

namespace VideoPlayer.Core.Summary;

public sealed record TranscriptSection(double Start, double End, string Text)
{
    public double Length => Math.Max(0, End - Start);
}

/// <summary>Cuts a transcript into time sections small enough for one model call, and picks the frame time of each.</summary>
public static class TranscriptSections
{
    public const int MaxSections = 12;
    public const int MaxChars = 5000;
    public const double MinWindowSeconds = 120;

    private sealed class Group(double bucket, double start)
    {
        public double Bucket { get; } = bucket;
        public double Start { get; } = start;
        public List<string> Texts { get; } = [];
        public int Chars { get; set; }
    }

    public static IReadOnlyList<TranscriptSection> Build(
        IReadOnlyList<SubtitleLine> lines,
        double durationSeconds,
        int maxSections = MaxSections,
        int maxChars = MaxChars)
    {
        var ordered = lines
            .Where(line => !string.IsNullOrWhiteSpace(line.Text))
            .OrderBy(line => line.Start)
            .ToList();
        if (ordered.Count == 0)
        {
            return [];
        }

        var total = durationSeconds > ordered[^1].Start ? durationSeconds : ordered[^1].Start + 30;
        var window = Math.Max(MinWindowSeconds, Math.Ceiling(total / Math.Max(1, maxSections)));

        var groups = new List<Group>();
        foreach (var line in ordered)
        {
            var text = line.Text.Trim();
            var start = Math.Max(0, line.Start);
            var bucket = Math.Floor(start / window);
            if (groups.Count == 0 || bucket > groups[^1].Bucket || groups[^1].Chars + text.Length > maxChars)
            {
                groups.Add(new Group(bucket, start));
            }

            var group = groups[^1];
            group.Texts.Add(text);
            group.Chars += text.Length + 1;
        }

        var sections = new List<TranscriptSection>(groups.Count);
        for (var i = 0; i < groups.Count; i++)
        {
            var end = i + 1 < groups.Count ? groups[i + 1].Start : total;
            sections.Add(new TranscriptSection(groups[i].Start, Math.Max(end, groups[i].Start), string.Join('\n', groups[i].Texts)));
        }

        return sections;
    }

    /// <summary>A moment a little after the section starts, so the picture is not the cut itself.</summary>
    public static double FrameTime(TranscriptSection section, double durationSeconds)
    {
        var time = section.Start + Math.Min(20, section.Length * 0.15);
        if (durationSeconds > 1)
        {
            time = Math.Min(time, durationSeconds - 1);
        }

        return Math.Max(0, time);
    }
}
