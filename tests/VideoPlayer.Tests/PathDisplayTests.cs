using VideoPlayer.Core.Shell;

namespace VideoPlayer.Tests;

public class PathDisplayTests
{
    [Fact]
    public void A_short_path_is_shown_whole_and_empty_input_is_empty()
    {
        Assert.Equal(@"C:\Users\kim\Videos\구간", PathDisplay.Shorten(@"C:\Users\kim\Videos\구간"));
        Assert.Equal("", PathDisplay.Shorten(null));
        Assert.Equal("", PathDisplay.Shorten("  "));
    }

    [Fact]
    public void A_long_path_keeps_the_drive_and_the_last_folders_and_never_exceeds_the_limit()
    {
        var path = @"C:\Users\kimminjun\AppData\Local\Some Long Product Name\Exports\2026-12\구간";
        var shown = PathDisplay.Shorten(path);
        Assert.True(shown.Length <= PathDisplay.BannerMaxChars, shown);
        Assert.StartsWith(@"C:\", shown);
        Assert.EndsWith(@"2026-12\구간", shown);
        Assert.Contains("…", shown);
    }

    [Fact]
    public void A_network_path_keeps_its_two_leading_separators()
    {
        var path = @"\\nas-server\media-library\shows\season-one-long-name\clips\2026-12\구간모음";
        Assert.True(path.Length > PathDisplay.BannerMaxChars);
        var shown = PathDisplay.Shorten(path);
        Assert.StartsWith(@"\\nas-server\", shown);
        Assert.EndsWith(@"2026-12\구간모음", shown);
        Assert.Contains("…", shown);
        Assert.True(shown.Length <= PathDisplay.BannerMaxChars, shown);

        var slashes = PathDisplay.Shorten("//nas-server/media-library/shows/season-one-long-name/clips/2026-12/구간모음");
        Assert.StartsWith("//nas-server/", slashes);
        Assert.Contains("…", slashes);
    }

    [Fact]
    public void A_path_without_enough_parts_is_cut_in_the_middle()
    {
        var shown = PathDisplay.Shorten(new string('a', 30) + "/" + new string('b', 40), 20);
        Assert.Equal(20, shown.Length);
        Assert.Contains("…", shown);
    }
}
