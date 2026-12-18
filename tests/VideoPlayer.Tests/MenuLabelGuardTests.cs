using System.Text.RegularExpressions;
using VideoPlayer.Core.Playback;
using VideoPlayer.Core.Shell;

namespace VideoPlayer.Tests;

// Answers: do the menu strings agree with each other and with the README? Whether the wording is good is for people to judge.
public class MenuLabelGuardTests
{
    private static readonly string[] BareAbbreviations = ["CC", "I/O", "URL"];

    [Fact]
    public void Menu_headers_in_the_main_window_are_unique_and_use_no_bare_abbreviation()
    {
        var xaml = ReadRepoFile(Path.Combine("src", "VideoPlayer.App", "MainWindow.xaml"));
        var menuStart = xaml.IndexOf("<ContextMenu", StringComparison.Ordinal);
        var menuEnd = xaml.IndexOf("</ContextMenu>", StringComparison.Ordinal);
        Assert.True(menuStart >= 0 && menuEnd > menuStart);

        var headers = Regex.Matches(xaml[menuStart..menuEnd], "<MenuItem[^>]*Header=\"([^\"]+)\"")
            .Select(match => match.Groups[1].Value)
            .ToList();
        Assert.True(headers.Count > 20);

        var duplicates = headers.GroupBy(header => header).Where(group => group.Count() > 1).Select(group => group.Key).ToList();
        Assert.Empty(duplicates);

        foreach (var header in headers)
        {
            AssertNoBareAbbreviation(header);
        }
    }

    [Fact]
    public void Shared_labels_have_no_bare_abbreviation_and_one_meaning_each()
    {
        foreach (var label in UiCopy.FileMenuItems.Concat(UiCopy.ViewMenuItems).Append(UiCopy.Captions).Append(LoopRange.ItemHeader))
        {
            AssertNoBareAbbreviation(label);
        }

        // 종료 used to mean both "quit" and "range end".
        Assert.Equal("프로그램 종료", UiCopy.Exit);
        Assert.NotEqual(UiCopy.RangeLabelEnd, UiCopy.Exit);
        Assert.DoesNotContain("종료", UiCopy.RangeLabelEnd);
    }

    [Fact]
    public void Readme_names_the_labels_the_code_uses()
    {
        var readme = ReadRepoFile("README.md");
        foreach (var label in new[]
        {
            UiCopy.Exit, UiCopy.Captions, UiCopy.SkipToHere, UiCopy.OpenUrl, UiCopy.JumpSeconds,
            UiCopy.RangeClearHeader, FitModes.ContainLabel
        })
        {
            Assert.Contains(label, readme, StringComparison.Ordinal);
        }

        Assert.DoesNotContain("URL 열기", readme, StringComparison.Ordinal);
        Assert.DoesNotContain("점프 초", readme, StringComparison.Ordinal);
        Assert.DoesNotContain("여기까지 스킵", readme, StringComparison.Ordinal);
    }

    private static void AssertNoBareAbbreviation(string label)
    {
        foreach (var abbreviation in BareAbbreviations)
        {
            var bare = Regex.IsMatch(label, $@"(^|[^A-Za-z]){Regex.Escape(abbreviation)}($|[^A-Za-z])");
            Assert.False(bare, $"'{label}' uses the bare abbreviation {abbreviation}");
        }
    }

    private static string ReadRepoFile(string relative)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, relative);
            if (File.Exists(candidate))
            {
                return File.ReadAllText(candidate);
            }

            dir = dir.Parent;
        }

        throw new FileNotFoundException(relative);
    }
}
