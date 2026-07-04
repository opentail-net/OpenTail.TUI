namespace OpenTail.TUI.Tests;

public class ModalHelperTests
{
    [Fact]
    public void CenterRect_CentersSmallerRectWithinContainer()
    {
        var container = new Rect(0, 0, 20, 10);

        var result = ModalHelper.CenterRect(container, width: 10, height: 4);

        Assert.Equal(new Rect(5, 3, 10, 4), result);
    }

    [Fact]
    public void CenterRect_HonorsANonZeroContainerOrigin()
    {
        var container = new Rect(100, 50, 20, 10);

        var result = ModalHelper.CenterRect(container, width: 10, height: 4);

        Assert.Equal(105, result.X);
        Assert.Equal(53, result.Y);
    }

    [Fact]
    public void CenterRect_RequestedSizeLargerThanContainer_ClampsToContainerSize()
    {
        var container = new Rect(0, 0, 10, 10);

        var result = ModalHelper.CenterRect(container, width: 999, height: 999);

        Assert.Equal(10, result.Width);
        Assert.Equal(10, result.Height);
    }

    [Fact]
    public void CenterRect_RequestedSizeLargerThanContainer_NeverProducesNegativeOrigin()
    {
        var container = new Rect(5, 5, 10, 10);

        var result = ModalHelper.CenterRect(container, width: 999, height: 999);

        Assert.Equal(5, result.X);
        Assert.Equal(5, result.Y);
    }

    [Fact]
    public void FillCentered_ReturnsTheSameRectAsCenterRect()
    {
        var container = new Rect(0, 0, 20, 10);
        var buffer = new CellBuffer(20, 10);

        var result = ModalHelper.FillCentered(container, 10, 4, Style.Default, buffer);

        Assert.Equal(ModalHelper.CenterRect(container, 10, 4), result);
    }

    [Fact]
    public void FillCentered_FillsEveryCellInTheModalAreaWithTheGivenStyle()
    {
        var container = new Rect(0, 0, 20, 10);
        var buffer = new CellBuffer(20, 10);
        var fillStyle = Style.Default.WithBackground(Color.Black);

        var area = ModalHelper.FillCentered(container, 6, 3, fillStyle, buffer);

        for (var y = area.Y; y < area.Bottom; y++)
        for (var x = area.X; x < area.Right; x++)
            Assert.Equal(fillStyle, buffer[x, y].Style);
    }

    [Fact]
    public void FillCentered_DoesNotTouchCellsOutsideTheModalArea()
    {
        var container = new Rect(0, 0, 20, 10);
        var buffer = new CellBuffer(20, 10);

        var area = ModalHelper.FillCentered(container, 6, 3, Style.Default.WithBackground(Color.Black), buffer);

        Assert.Equal(Cell.Empty, buffer[0, 0]);
        Assert.True(area.X > 0); // sanity: the modal really is inset from the corner we just checked
    }

    [Fact]
    public void RenderShadow_PlacesShadowCellsBelowAndRightOfThePopup()
    {
        var buffer = new CellBuffer(10, 10);
        var popup = new Rect(1, 1, 4, 3);

        ModalHelper.RenderShadow(popup, buffer);

        Assert.Equal(new Rune(' '), buffer[popup.Right, popup.Y + 1].Rune);
        Assert.Equal(new Rune(' '), buffer[popup.X + 1, popup.Bottom].Rune);
    }

    [Fact]
    public void RenderShadow_PopupAtBufferEdge_DoesNotThrow()
    {
        var buffer = new CellBuffer(5, 5);
        var popup = new Rect(0, 0, 5, 5); // shadow would fall entirely outside the buffer

        var exception = Record.Exception(() => ModalHelper.RenderShadow(popup, buffer));

        Assert.Null(exception);
    }
}
