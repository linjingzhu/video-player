using System.Globalization;
using System.Net;
using System.Text;
using VideoPlayer.Core.Transcripts;

namespace VideoPlayer.Core.Summary;

public sealed record SummarySectionResult(TranscriptSection Section, string? Heading, string? Summary, byte[]? Frame);

public sealed record SummaryDocument(
    string Title,
    string TranscriptSource,
    double DurationSeconds,
    string? VideoId,
    string? ModelName,
    string? Overview,
    IReadOnlyList<string> Points,
    IReadOnlyList<SummarySectionResult> Sections,
    IReadOnlyList<string> Notes,
    DateTimeOffset CreatedAt);

/// <summary>One self-contained page: styles inline, pictures embedded, nothing loaded from the network.</summary>
public static class SummaryHtml
{
    public const string FileSuffix = "-요약.html";

    public static string Render(SummaryDocument document)
    {
        var html = new StringBuilder(64 * 1024);
        html.Append("<!DOCTYPE html>\n<html lang=\"ko\">\n<head>\n<meta charset=\"utf-8\">\n");
        html.Append("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">\n");
        html.Append("<meta http-equiv=\"Content-Security-Policy\" content=\"default-src 'none'; img-src data:; style-src 'unsafe-inline'\">\n");
        html.Append("<title>").Append(Encode(document.Title)).Append(" · 요약</title>\n<style>").Append(Css).Append("</style>\n</head>\n<body>\n<main>\n");

        html.Append("<header>\n<h1>").Append(Encode(document.Title)).Append("</h1>\n<p class=\"meta\">");
        html.Append("길이 ").Append(SummaryPrompts.Clock(document.DurationSeconds));
        html.Append(" · ").Append(Encode(document.TranscriptSource));
        if (!string.IsNullOrEmpty(document.ModelName))
        {
            html.Append(" · 요약 ").Append(Encode(document.ModelName));
        }

        html.Append("</p>\n</header>\n");

        if (document.Notes.Count > 0)
        {
            html.Append("<ul class=\"notes\">");
            foreach (var note in document.Notes)
            {
                html.Append("<li>").Append(Encode(note)).Append("</li>");
            }

            html.Append("</ul>\n");
        }

        if (!string.IsNullOrWhiteSpace(document.Overview) || document.Points.Count > 0)
        {
            html.Append("<section class=\"overview\">\n<h2>한눈에 보기</h2>\n");
            if (!string.IsNullOrWhiteSpace(document.Overview))
            {
                html.Append("<p>").Append(Encode(document.Overview)).Append("</p>\n");
            }

            if (document.Points.Count > 0)
            {
                html.Append("<ul>");
                foreach (var point in document.Points)
                {
                    html.Append("<li>").Append(Encode(point)).Append("</li>");
                }

                html.Append("</ul>\n");
            }

            html.Append("</section>\n");
        }

        for (var i = 0; i < document.Sections.Count; i++)
        {
            Section(html, document, document.Sections[i], i + 1);
        }

        html.Append("<footer>이어서 플레이어에서 ")
            .Append(document.CreatedAt.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture))
            .Append(" 만듦</footer>\n</main>\n</body>\n</html>\n");
        return html.ToString();
    }

    public static string FileName(string? title, string? videoId)
    {
        var name = TranscriptDocument.SanitizeTitle(title, 80);
        if (name.Length == 0)
        {
            name = TranscriptDocument.SanitizeTitle(videoId, 40);
        }

        return (name.Length == 0 ? "video" : name) + FileSuffix;
    }

    /// <summary>The file name in the folder, with " (2)", " (3)" … when it already exists. Nothing is overwritten.</summary>
    public static string UniquePath(string folder, string fileName, Func<string, bool>? exists = null)
    {
        exists ??= File.Exists;
        var path = Path.Combine(folder, fileName);
        if (!exists(path))
        {
            return path;
        }

        var stem = fileName[..^FileSuffix.Length];
        for (var n = 2; n < 1000; n++)
        {
            var candidate = Path.Combine(folder, $"{stem} ({n}){FileSuffix}");
            if (!exists(candidate))
            {
                return candidate;
            }
        }

        return Path.Combine(folder, $"{stem} ({Guid.NewGuid():N}){FileSuffix}");
    }

    private static void Section(StringBuilder html, SummaryDocument document, SummarySectionResult result, int number)
    {
        var section = result.Section;
        html.Append("<section class=\"part\" id=\"s").Append(number).Append("\">\n");
        if (result.Frame is { Length: > 0 } frame)
        {
            html.Append("<img alt=\"").Append(Encode(SummaryPrompts.Clock(section.Start))).Append(" 장면\" src=\"data:image/jpeg;base64,")
                .Append(Convert.ToBase64String(frame)).Append("\">\n");
        }

        html.Append("<div class=\"body\">\n<h2>");
        html.Append(Time(document.VideoId, section.Start));
        html.Append(' ').Append(Encode(string.IsNullOrWhiteSpace(result.Heading) ? $"구간 {number}" : result.Heading)).Append("</h2>\n");
        if (!string.IsNullOrWhiteSpace(result.Summary))
        {
            html.Append("<p>").Append(Encode(result.Summary).Replace("\n", "<br>")).Append("</p>\n");
        }

        html.Append("<details><summary>대본 보기</summary><p class=\"script\">")
            .Append(Encode(section.Text).Replace("\n", "<br>")).Append("</p></details>\n</div>\n</section>\n");
    }

    private static string Time(string? videoId, double seconds)
    {
        var label = SummaryPrompts.Clock(seconds);
        if (string.IsNullOrEmpty(videoId) || !System.Text.RegularExpressions.Regex.IsMatch(videoId, "^[A-Za-z0-9_-]{6,20}$"))
        {
            return $"<span class=\"time\">{label}</span>";
        }

        var url = $"https://www.youtube.com/watch?v={videoId}&amp;t={(long)Math.Max(0, seconds)}s";
        return $"<a class=\"time\" href=\"{url}\" target=\"_blank\" rel=\"noopener noreferrer\">{label}</a>";
    }

    private static string Encode(string? text) => WebUtility.HtmlEncode(text ?? "");

    private const string Css =
        "*{box-sizing:border-box}body{word-break:keep-all;overflow-wrap:anywhere;margin:0;background:#1c1c1e;color:#f2f2f7;font:16px/1.65 'Segoe UI','Malgun Gothic',sans-serif}" +
        "main{max-width:880px;margin:0 auto;padding:32px 20px 48px}h1{font-size:26px;line-height:1.3;margin:0 0 6px}" +
        "h2{font-size:17px;margin:0 0 8px}.meta{color:#aeaeb2;font-size:13px;margin:0 0 20px}" +
        ".notes{background:#3a2d12;border-radius:8px;padding:10px 16px 10px 32px;font-size:14px;color:#ffd9a0}" +
        ".overview{background:#2c2c2e;border-radius:8px;padding:16px 20px;margin:0 0 24px}.overview h2{color:#d1d1d6}" +
        ".overview ul{margin:8px 0 0;padding-left:20px}.part{display:flex;gap:16px;background:#2c2c2e;border-radius:8px;overflow:hidden;margin:0 0 16px}" +
        ".part img{width:260px;height:auto;object-fit:cover;align-self:flex-start;flex:none}.body{padding:14px 16px 12px 0;min-width:0;flex:1}" +
        ".part:not(:has(img)) .body{padding-left:16px}.time{display:inline-block;background:#48484a;color:#fff;border-radius:4px;padding:0 8px;" +
        "font-size:13px;margin-right:4px;text-decoration:none}a.time:hover{background:#636366}p{margin:0 0 8px}" +
        "details{color:#aeaeb2;font-size:14px}summary{cursor:pointer}.script{margin-top:8px;color:#c7c7cc}" +
        "footer{color:#8e8e93;font-size:12px;margin-top:24px}@media(max-width:640px){.part{flex-direction:column}.part img{width:100%}" +
        ".body{padding:0 16px 12px}}@media print{body{background:#fff;color:#000}.part,.overview{background:#fff;border:1px solid #ccc}}";
}
