using VideoPlayer.Core.Safety;

namespace VideoPlayer.Core.Library;

public static class RecentFilesMenu
{
    public const int MaxVisible = 10;
    public const string MenuHeader = "최근 파일";
    public const string MissingLabel = "(없음)";
    public const string EmptyLabel = "최근 파일이 없습니다.";
    public const string ClearLabel = "목록 비우기";
    public const string MissingRemoved = "파일을 찾을 수 없어 최근 파일에서 지웠습니다.";

    public readonly record struct Entry(string Path, string Label, bool Missing);

    /// <summary>Emptying the list also takes the resume offer away, so there is something to empty while either is there.</summary>
    public static bool CanClear(int entries, bool resumeOffered) => entries > 0 || resumeOffered;

    public static IReadOnlyList<Entry> Build(IEnumerable<RecentItem> items, Func<string, bool> exists)
    {
        var result = new List<Entry>();
        foreach (var item in items)
        {
            if (string.IsNullOrWhiteSpace(item.Path)
                || PathValidator.IsRemoteUri(item.Path)
                || PathValidator.LooksLikeUnc(item.Path))
            {
                continue;
            }

            if (result.Count >= MaxVisible)
            {
                break;
            }

            var missing = !exists(item.Path);
            var name = FileNameSanitizer.ForDisplay(Path.GetFileNameWithoutExtension(item.Path));
            result.Add(new Entry(item.Path, missing ? $"{name} {MissingLabel}" : name, missing));
        }

        return result;
    }
}
