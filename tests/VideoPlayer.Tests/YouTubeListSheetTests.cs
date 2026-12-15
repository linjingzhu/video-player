using System.Text.RegularExpressions;
using VideoPlayer.Core.Playback;

namespace VideoPlayer.Tests;

public class YouTubeListSheetTests
{
    private const string A = "AAAAAAAAAAA";
    private const string B = "BBBBBBBBBBB";

    [Fact]
    public void Remove_and_clear_change_the_list_and_survive_a_restart()
    {
        using var workspace = new TempWorkspace();
        var session = new PlaybackSession(new FakeMediaEngine(), workspace.Data, ytdlpResolver: () => "yt-dlp.exe");
        session.AddYouTubeLinks($"https://youtu.be/{A} https://youtu.be/{B}", "yt-dlp.exe");

        Assert.True(session.RemoveYouTubeListItem(A));
        Assert.False(session.RemoveYouTubeListItem(A));
        var reopened = new PlaybackSession(new FakeMediaEngine(), workspace.Data, ytdlpResolver: () => "yt-dlp.exe");
        Assert.Equal([B], reopened.YouTubeList.Items.Select(item => item.Id));

        reopened.ClearYouTubeList();
        var again = new PlaybackSession(new FakeMediaEngine(), workspace.Data, ytdlpResolver: () => "yt-dlp.exe");
        Assert.Empty(again.YouTubeList.Items);
    }

    [Fact]
    public void Sheet_uses_its_own_theme_with_line_icons_and_no_lime_or_app_brushes()
    {
        var theme = RepoSources.Read(Path.Combine("src", "VideoPlayer.App", "Sheets", "YouTubeSheetTheme.xaml"));
        var sheet = RepoSources.Read(Path.Combine("src", "VideoPlayer.App", "Sheets", "YouTubeListSheet.xaml"));
        var app = RepoSources.Read(Path.Combine("src", "VideoPlayer.App", "App.xaml"));

        Assert.Contains("007AFF", theme, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("F5F5F7", theme, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("YouTubeSheetTheme.xaml", sheet, StringComparison.Ordinal);
        Assert.DoesNotContain("YtAccentBrush", app, StringComparison.Ordinal);
        foreach (var text in new[] { theme, sheet })
        {
            Assert.DoesNotContain("C6FF00", text, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("4DBA6C", text, StringComparison.OrdinalIgnoreCase);
        }

        Assert.DoesNotMatch(new Regex("<Path\\b[^>]*\\sData=\"(?!\\{)"), sheet);
        Assert.DoesNotContain("SkinA", sheet, StringComparison.Ordinal);
    }

    [Fact]
    public void Every_static_resource_the_sheet_uses_is_defined_in_its_theme()
    {
        var theme = RepoSources.Read(Path.Combine("src", "VideoPlayer.App", "Sheets", "YouTubeSheetTheme.xaml"));
        var sheet = RepoSources.Read(Path.Combine("src", "VideoPlayer.App", "Sheets", "YouTubeListSheet.xaml"));
        var defined = Regex.Matches(theme, "x:Key=\"([^\"]+)\"").Select(match => match.Groups[1].Value).ToHashSet();
        var used = Regex.Matches(sheet, "\\{StaticResource ([^}]+)\\}").Select(match => match.Groups[1].Value).Distinct().ToList();

        Assert.NotEmpty(used);
        Assert.All(used, key => Assert.Contains(key, defined));
    }
}
