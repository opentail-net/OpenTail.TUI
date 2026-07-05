namespace OpenTail.TUI.Tests;

public class RectExtensionsPadTests
{
    [Fact]
    public void Pad_OneArg_MatchesInsetForTheSameAmount()
    {
        var rect = new Rect(0, 0, 20, 10);

        Assert.Equal(rect.Inset(3), rect.Pad(3));
    }

    [Fact]
    public void Pad_TwoArg_MatchesInsetForTheSameHorizontalAndVertical()
    {
        var rect = new Rect(0, 0, 20, 10);

        Assert.Equal(rect.Inset(2, 4), rect.Pad(2, 4));
    }

    [Fact]
    public void Pad_FourArg_AppliesIndependentAmountsPerSide()
    {
        var rect = new Rect(0, 0, 20, 10);

        var result = rect.Pad(left: 1, top: 2, right: 3, bottom: 4);

        Assert.Equal(new Rect(1, 2, 16, 4), result);
    }

    [Fact]
    public void Pad_FourArg_ClampsRatherThanGoingNegativeWhenOversized()
    {
        var rect = new Rect(0, 0, 5, 5);

        var result = rect.Pad(left: 10, top: 10, right: 10, bottom: 10);

        Assert.Equal(0, result.Width);
        Assert.Equal(0, result.Height);
    }
}
