namespace OpenTail.TUI.Tests;

public class PaginatorTests
{
    private static string RowText(CellBuffer buffer, int y = 0)
    {
        var sb = new StringBuilder();
        for (var x = 0; x < buffer.Width; x++) sb.Append(buffer[x, y].Rune.ToString());
        return sb.ToString();
    }

    private static KeyMsg Key(ConsoleKey key) => new(key, '\0', false, false, false);

    [Fact]
    public void DefaultValue_IsOneValidPageZero()
    {
        var pager = default(PaginatorState);

        Assert.Equal(1, pager.PageCount);
        Assert.Equal(0, pager.Page);
        Assert.True(pager.IsFirst && pager.IsLast);
    }

    [Theory]
    [InlineData(0, 10, 1)]
    [InlineData(10, 10, 1)]
    [InlineData(11, 10, 2)]
    [InlineData(25, 10, 3)]
    public void ForItems_CountsPagesAndNeverFewerThanOne(int total, int perPage, int expectedPages)
    {
        Assert.Equal(expectedPages, PaginatorState.ForItems(total, perPage).PageCount);
    }

    [Fact]
    public void ForItems_RejectsNegativeTotalAndNonPositivePageSize()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => PaginatorState.ForItems(-1, 10));
        Assert.Throws<ArgumentOutOfRangeException>(() => PaginatorState.ForItems(10, 0));
    }

    [Fact]
    public void Constructor_ClampsAnOutOfRangePage()
    {
        Assert.Equal(2, new PaginatorState(3, 9).Page);
        Assert.Equal(0, new PaginatorState(3, -4).Page);
    }

    [Fact]
    public void Constructor_RejectsZeroPages()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new PaginatorState(0));
    }

    [Fact]
    public void Next_and_Previous_stop_at_the_ends_instead_of_wrapping()
    {
        var pager = new PaginatorState(3, 0);

        Assert.Equal(0, pager.Previous().Page);
        Assert.Equal(1, pager.Next().Page);
        Assert.Equal(2, new PaginatorState(3, 2).Next().Page);
    }

    [Fact]
    public void ItemRange_GivesTheSliceOfTheCurrentPage()
    {
        var page2 = new PaginatorState(3, 2);
        var page0 = new PaginatorState(3, 0);

        Assert.Equal((20, 5), page2.ItemRange(25, 10));
        Assert.Equal((0, 10), page0.ItemRange(25, 10));
    }

    [Fact]
    public void ItemRange_OfAnEmptyListHasNoItems()
    {
        Assert.Equal((0, 0), default(PaginatorState).ItemRange(0, 10));
    }

    [Fact]
    public void HandleKey_MovesWithArrowsPageKeysAndEnds()
    {
        var pager = new PaginatorState(4, 1);

        Assert.Equal(2, pager.HandleKey(Key(ConsoleKey.RightArrow)).Page);
        Assert.Equal(2, pager.HandleKey(Key(ConsoleKey.PageDown)).Page);
        Assert.Equal(0, pager.HandleKey(Key(ConsoleKey.LeftArrow)).Page);
        Assert.Equal(0, pager.HandleKey(Key(ConsoleKey.PageUp)).Page);
        Assert.Equal(0, pager.HandleKey(Key(ConsoleKey.Home)).Page);
        Assert.Equal(3, pager.HandleKey(Key(ConsoleKey.End)).Page);
    }

    [Fact]
    public void HandleKey_IgnoresOtherKeys()
    {
        var pager = new PaginatorState(4, 1);

        Assert.Equal(pager, pager.HandleKey(Key(ConsoleKey.A)));
    }

    [Fact]
    public void Numeric_ShowsPageOverCount()
    {
        Assert.Equal("2/3", PaginatorView.Text(new PaginatorState(3, 1), PaginatorForm.Numeric));
    }

    [Fact]
    public void Dots_FillOnlyTheCurrentPage()
    {
        Assert.Equal("○•○", PaginatorView.Text(new PaginatorState(3, 1), PaginatorForm.Dots));
    }

    [Fact]
    public void View_RendersTheTextInTheArea()
    {
        var buffer = new CellBuffer(20, 1);

        new PaginatorView(new PaginatorState(12, 4), PaginatorForm.Numeric, Style.Default)
            .Render(new Rect(0, 0, 20, 1), buffer);

        Assert.StartsWith("5/12", RowText(buffer), StringComparison.Ordinal);
    }

    [Fact]
    public void View_WithAZeroSizedArea_DrawsNothing()
    {
        var buffer = new CellBuffer(10, 1);

        new PaginatorView(new PaginatorState(3, 1), PaginatorForm.Numeric, Style.Default)
            .Render(new Rect(0, 0, 0, 0), buffer);

        Assert.Equal(" ", buffer[0, 0].Rune.ToString());
    }
}
