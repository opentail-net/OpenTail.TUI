namespace OpenTail.TUI.Tests;

public class RowClickTests
{
    [Fact]
    public void Index_ClickOnFirstVisibleRow_ReturnsScrollOffset()
    {
        var index = RowClick.Index(clickY: 5, listTopY: 5, scrollOffset: 10, visibleCount: 3);

        Assert.Equal(10, index);
    }

    [Fact]
    public void Index_ClickOnLaterVisibleRow_AddsRowOffsetToScrollOffset()
    {
        var index = RowClick.Index(clickY: 7, listTopY: 5, scrollOffset: 10, visibleCount: 3);

        Assert.Equal(12, index);
    }

    [Fact]
    public void Index_ClickAboveTheListTop_ReturnsNull()
    {
        var index = RowClick.Index(clickY: 4, listTopY: 5, scrollOffset: 0, visibleCount: 10);

        Assert.Null(index);
    }

    [Fact]
    public void Index_ClickBeyondVisibleCount_ReturnsNull()
    {
        var index = RowClick.Index(clickY: 8, listTopY: 5, scrollOffset: 0, visibleCount: 3);

        Assert.Null(index);
    }

    [Fact]
    public void Index_ZeroVisibleCount_AlwaysReturnsNull()
    {
        var index = RowClick.Index(clickY: 5, listTopY: 5, scrollOffset: 0, visibleCount: 0);

        Assert.Null(index);
    }

    [Fact]
    public void Index_MultiRowHeight_DividesClickIntoTheCorrectLogicalRow()
    {
        // Rows are 2 terminal lines tall (e.g. PromptProfileScreen) — a click 3 lines down from
        // the top lands on logical row 1, not row 3.
        var index = RowClick.Index(clickY: 8, listTopY: 5, scrollOffset: 0, visibleCount: 5, rowHeight: 2);

        Assert.Equal(1, index);
    }

    [Fact]
    public void Index_RowHeightZeroOrNegative_ReturnsNull()
    {
        Assert.Null(RowClick.Index(clickY: 5, listTopY: 5, scrollOffset: 0, visibleCount: 5, rowHeight: 0));
        Assert.Null(RowClick.Index(clickY: 5, listTopY: 5, scrollOffset: 0, visibleCount: 5, rowHeight: -1));
    }

    [Theory]
    [InlineData(3, 3, true)]
    [InlineData(3, 4, false)]
    public void IsActivate_TrueOnlyWhenClickedIndexMatchesSelectedIndex(int clicked, int selected, bool expected)
    {
        Assert.Equal(expected, RowClick.IsActivate(clicked, selected));
    }

    [Theory]
    [InlineData(MouseButton.Left, 3, 4, false)]
    [InlineData(MouseButton.Left, 3, 3, true)]
    [InlineData(MouseButton.LeftDouble, 3, 4, true)]
    public void IsActivate_WithMouseButton_TreatsDoubleClickAsActivation(MouseButton button, int clicked, int selected, bool expected)
    {
        Assert.Equal(expected, RowClick.IsActivate(clicked, selected, button));
    }
}
