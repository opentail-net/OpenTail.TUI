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

// A modal asked for at 60 by 12 inside a 30 by 6 container is clamped to the container. Its text must be clipped to the
// modal that was drawn, so nothing lands outside the container. The buffer is all 'X' around it to show what was touched.
public class ModalClippingTests
{
    private static readonly Rect Container = new(2, 2, 30, 6);

    private static CellBuffer FilledBuffer()
    {
        var buffer = new CellBuffer(50, 20);
        for (var y = 0; y < buffer.Height; y++)
        for (var x = 0; x < buffer.Width; x++)
            buffer.SetCell(x, y, new Rune('X'), Style.Default);
        return buffer;
    }

    private static void AssertOutsideIsUntouched(CellBuffer buffer, Rect container)
    {
        for (var y = 0; y < buffer.Height; y++)
        for (var x = 0; x < buffer.Width; x++)
        {
            var inside = x >= container.X && x < container.Right && y >= container.Y && y < container.Bottom;
            if (!inside)
                Assert.Equal(new Rune('X'), buffer[x, y].Rune);
        }
    }

    [Fact]
    public void MessageModal_ClampedToASmallerContainer_DrawsNothingOutsideIt()
    {
        var buffer = FilledBuffer();

        var modal = MessageModal.Draw(
            Container, buffer, 60, 12, "Title", Style.Default, new string('m', 200), Style.Default, Style.Default,
            footer: "Footer");

        Assert.Equal(Container, modal);
        AssertOutsideIsUntouched(buffer, Container);
    }

    [Fact]
    public void MessageModal_ClampedToASmallerContainer_KeepsTheFooterOnTheLastInnerRow()
    {
        var buffer = FilledBuffer();

        var modal = MessageModal.Draw(
            Container, buffer, 60, 12, "Title", Style.Default, "Message", Style.Default, Style.Default, footer: "Footer");

        // The footer used to sit at the requested height, 10 rows down; the drawn modal is 6 rows high.
        Assert.Equal(new Rune('F'), buffer[modal.X + 2, modal.Bottom - 2].Rune);
    }

    [Fact]
    public void MessageModal_BorderedAndClampedToTwoRows_DrawsNothingOutsideIt()
    {
        var buffer = FilledBuffer();
        var short2 = new Rect(2, 2, 30, 2);

        MessageModal.Draw(
            short2, buffer, 60, 12, "Title", Style.Default, "Message", Style.Default, Style.Default,
            footer: "Footer", bordered: true);

        AssertOutsideIsUntouched(buffer, short2);
    }

    [Fact]
    public void MessageModal_Bordered_FullSize_StillDrawsTheMessageInside()
    {
        var buffer = FilledBuffer();
        var roomy = new Rect(2, 2, 30, 12);

        var modal = MessageModal.Draw(
            roomy, buffer, 30, 6, "Title", Style.Default, "Hello", Style.Default, Style.Default, bordered: true);

        Assert.Equal(new Rune('H'), buffer[modal.X + 2, modal.Y + 2].Rune);
    }

    [Fact]
    public void ListSelectModal_ClampedToASmallerContainer_DrawsNothingOutsideIt()
    {
        var buffer = FilledBuffer();
        var items = Enumerable.Range(0, 10).Select(i => $"item {i}").ToList();

        // A title longer than the container: at the requested width it would run 56 columns past the modal's left edge.
        ListSelectModal.Draw(
            Container, buffer, 60, 20, new string('t', 100), Style.Default, Style.Default, items, 0, Style.Default, Style.Default);

        AssertOutsideIsUntouched(buffer, Container);
    }

    [Fact]
    public void ListSelectModal_EmptyListWithAMessage_InATwoRowContainer_DrawsNothingOutsideIt()
    {
        var buffer = FilledBuffer();
        var shortContainer = new Rect(2, 2, 30, 2);

        ListSelectModal.Draw(
            shortContainer, buffer, 60, 20, "Pick", Style.Default, Style.Default, Array.Empty<string>(), 0,
            Style.Default, Style.Default, emptyMessage: "Nothing here");

        AssertOutsideIsUntouched(buffer, shortContainer);
    }
}
