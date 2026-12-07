using VideoPlayer.Core.Shell;

namespace VideoPlayer.Tests;

public class SkinCTokenTests
{
    [Fact]
    public void Density_matches_skin_a()
    {
        Assert.Equal(SkinA.BodySize, SkinC.BodySize);
        Assert.Equal(13, SkinC.BodySize);
        Assert.Equal(15, SkinC.TitleSize);
        Assert.Equal(11, SkinC.MetaSize);
        Assert.Equal(new[] { 8, 16, 24, 32 }, SkinC.SpacingScale);
        Assert.DoesNotContain(4, SkinC.SpacingScale);
        Assert.DoesNotContain(12, SkinC.SpacingScale);
        Assert.Equal(8, SkinC.SpacingMin);
        Assert.Equal(32, SkinC.SpacingMax);
        Assert.Equal(SkinA.SpacingScale, SkinC.SpacingScale);
    }

    [Fact]
    public void Colors_match_shared_lock()
    {
        Assert.Equal("#000000", SkinC.Background);
        Assert.Equal("#1C1C1E", SkinC.Panel);
        Assert.Equal("#3A3A3C", SkinC.Border);
        Assert.Equal(1.0, SkinC.BorderOpacity);
        Assert.Equal("#FFFFFF", SkinC.Text);
        Assert.Equal("#8E8E93", SkinC.Secondary);
        Assert.Equal("#0A84FF", SkinC.Accent);
        Assert.Equal(SkinA.Accent, SkinC.Accent);
        Assert.Equal(6, SkinC.RadiusControl);
        Assert.Equal(10, SkinC.RadiusPanel);
        Assert.Equal(10, SkinC.RadiusWindow);
        Assert.Equal("Segoe UI", SkinC.FontFamily);
        Assert.True(SkinC.SelectionIsPanelPlusHairline);
        Assert.True(SkinC.BorderlessFolderIcons);
        Assert.False(SkinC.HoverIsCircularEightPercent);
        Assert.Equal("#0A84FF", SkinC.Accent);
    }
}
