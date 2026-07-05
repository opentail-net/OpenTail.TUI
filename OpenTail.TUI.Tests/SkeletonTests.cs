namespace OpenTail.TUI.Tests;

public class SkeletonTests
{
    [Theory]
    [InlineData(SkeletonAnimation.DiagonalWave)]
    [InlineData(SkeletonAnimation.HorizontalPulse)]
    [InlineData(SkeletonAnimation.Blink)]
    public void Render_AnyAnimation_FillsTheWholeAreaWithNonEmptyCells(SkeletonAnimation animation)
    {
        var buffer = new CellBuffer(6, 4);

        new Skeleton(tickFrame: 3, Style.Default, animation).Render(new Rect(0, 0, 6, 4), buffer);

        for (var y = 0; y < 4; y++)
        for (var x = 0; x < 6; x++)
            Assert.NotEqual(default, buffer[x, y].Rune);
    }

    [Fact]
    public void Render_ZeroSizedArea_DoesNotThrow()
    {
        var buffer = new CellBuffer(6, 4);

        var exception = Record.Exception(() => new Skeleton(0, Style.Default).Render(new Rect(0, 0, 0, 0), buffer));

        Assert.Null(exception);
    }

    [Fact]
    public void Render_DiagonalWave_AdvancingTickFrame_ShiftsThePattern()
    {
        var buffer1 = new CellBuffer(6, 4);
        var buffer2 = new CellBuffer(6, 4);

        new Skeleton(tickFrame: 0, Style.Default).Render(new Rect(0, 0, 6, 4), buffer1);
        new Skeleton(tickFrame: 10, Style.Default).Render(new Rect(0, 0, 6, 4), buffer2);

        var anyDifferent = false;
        for (var y = 0; y < 4; y++)
        for (var x = 0; x < 6; x++)
            if (buffer1[x, y].Rune != buffer2[x, y].Rune) anyDifferent = true;

        Assert.True(anyDifferent);
    }

    [Fact]
    public void Render_HorizontalPulse_EveryRowInAColumnSharesTheSameShade()
    {
        var buffer = new CellBuffer(8, 3);

        new Skeleton(tickFrame: 4, Style.Default, SkeletonAnimation.HorizontalPulse).Render(new Rect(0, 0, 8, 3), buffer);

        for (var x = 0; x < 8; x++)
        {
            var expected = buffer[x, 0].Rune;
            for (var y = 1; y < 3; y++)
                Assert.Equal(expected, buffer[x, y].Rune);
        }
    }

    [Fact]
    public void Render_Blink_EveryCellSharesTheSameShadeForAGivenFrame()
    {
        var buffer = new CellBuffer(5, 5);

        new Skeleton(tickFrame: 6, Style.Default, SkeletonAnimation.Blink).Render(new Rect(0, 0, 5, 5), buffer);

        var expected = buffer[0, 0].Rune;
        for (var y = 0; y < 5; y++)
        for (var x = 0; x < 5; x++)
            Assert.Equal(expected, buffer[x, y].Rune);
    }
}
