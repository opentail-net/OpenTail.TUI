namespace OpenTail.TUI.Tests;

public class AlignTests
{
    private static readonly Rect Container = new(10, 10, 100, 50);

    [Fact]
    public void Position_TopLeft_AnchorsAtContainerOrigin()
    {
        var result = Align.Position(Container, 20, 10, Alignment.TopLeft);

        Assert.Equal(new Rect(10, 10, 20, 10), result);
    }

    [Fact]
    public void Position_TopRight_AnchorsAtRightEdge()
    {
        var result = Align.Position(Container, 20, 10, Alignment.TopRight);

        Assert.Equal(110, result.Right);
        Assert.Equal(10, result.Y);
    }

    [Fact]
    public void Position_BottomLeft_AnchorsAtBottomEdge()
    {
        var result = Align.Position(Container, 20, 10, Alignment.BottomLeft);

        Assert.Equal(10, result.X);
        Assert.Equal(60, result.Bottom);
    }

    [Fact]
    public void Position_BottomRight_AnchorsAtBottomRightCorner()
    {
        var result = Align.Position(Container, 20, 10, Alignment.BottomRight);

        Assert.Equal(110, result.Right);
        Assert.Equal(60, result.Bottom);
    }

    [Fact]
    public void Position_Center_CentersOnBothAxes()
    {
        var result = Align.Position(Container, 20, 10, Alignment.Center);

        Assert.Equal(50, result.X);  // 10 + (100-20)/2
        Assert.Equal(30, result.Y);  // 10 + (50-10)/2
    }

    [Fact]
    public void Position_Left_CentersVerticallyOnly()
    {
        var result = Align.Position(Container, 20, 10, Alignment.Left);

        Assert.Equal(10, result.X);
        Assert.Equal(30, result.Y);
    }

    [Fact]
    public void Position_TopCenter_CentersHorizontallyOnly()
    {
        var result = Align.Position(Container, 20, 10, Alignment.TopCenter);

        Assert.Equal(50, result.X);
        Assert.Equal(10, result.Y);
    }

    [Fact]
    public void Position_OversizedRequest_ClampsToContainerSizeAndOrigin()
    {
        var result = Align.Position(Container, 999, 999, Alignment.Center);

        Assert.Equal(100, result.Width);
        Assert.Equal(50, result.Height);
        Assert.Equal(10, result.X);
        Assert.Equal(10, result.Y);
    }

    [Fact]
    public void Position_Center_MatchesModalHelperCenterRectForTheSameInputs()
    {
        // Both exist to solve overlapping problems — they should never visibly disagree.
        var viaAlign = Align.Position(Container, 30, 12, Alignment.Center);
        var viaModalHelper = ModalHelper.CenterRect(Container, 30, 12);

        Assert.Equal(viaModalHelper, viaAlign);
    }
}
