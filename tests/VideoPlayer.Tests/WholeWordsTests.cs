using VideoPlayer.Core.Shell;

namespace VideoPlayer.Tests;

public sealed class WholeWordsTests
{
    // Every character one unit wide.
    private static string Break(string text, double width) => WholeWords.Break(text, width, static piece => piece.Length);

    [Fact]
    public void A_text_that_fits_stays_as_it_is()
        => Assert.Equal("반복을 껐습니다.", Break("반복을 껐습니다.", 9));

    [Fact]
    public void Lines_end_at_a_space_and_never_inside_a_word()
        => Assert.Equal("AI 요약 없이 대본과\n화면만 저장했습니다.\n다시 만드세요.", Break("AI 요약 없이 대본과 화면만 저장했습니다. 다시 만드세요.", 13));

    [Fact]
    public void Lines_given_by_the_text_stay()
        => Assert.Equal("한 줄\n두 번째\n줄입니다", Break("한 줄\n두 번째 줄입니다", 6));

    // A file name can be longer than the line: it gets a line of its own, and the text block may cut it there.
    [Fact]
    public void A_word_wider_than_the_line_stands_alone()
        => Assert.Equal("저장됨 ·\n아주긴파일이름입니다.mp4\n끝", Break("저장됨 · 아주긴파일이름입니다.mp4 끝", 8));

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void Without_a_width_nothing_is_broken(double width)
        => Assert.Equal("하나 둘 셋", Break("하나 둘 셋", width));
}
