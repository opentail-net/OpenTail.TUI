namespace OpenTail.TUI.Tests;

/// <summary>Covers Table's newer features: border-type variants, per-column alignment,
/// selection highlighting, and scroll-offset clamping. Basic bordered/unbordered/star-column
/// layout is covered in RenderToStringTests.cs; virtualization windowing is covered in
/// TableDataGridTests.cs.</summary>
public class TableAdvancedTests
{
    private static IReadOnlyList<IReadOnlyList<Span>> Rows(params string[] values) =>
        values.Select(v => (IReadOnlyList<Span>)new[] { new Span(v, Style.Default) }).ToList();

    [Theory]
    [InlineData(BorderType.Square, '┌')]
    [InlineData(BorderType.Double, '╔')]
    [InlineData(BorderType.Heavy, '┏')]
    [InlineData(BorderType.Ascii, '+')]
    [InlineData(BorderType.Rounded, '╭')]
    public void Render_EachBorderType_DrawsItsOwnCornerGlyph(BorderType borderType, char expectedCorner)
    {
        var columns = new[] { new TableColumn("A", ColumnWidth.Fixed(5)) };
        var buffer = new CellBuffer(10, 5);

        new Table(columns, Rows("1"), Style.Default, bordered: true, borderType: borderType).Render(new Rect(0, 0, 10, 5), buffer);

        Assert.Equal(expectedCorner, buffer[0, 0].Rune.Value);
    }

    [Fact]
    public void Render_HeaderRightAlignment_PadsTheHeaderTextToTheRightEdgeOfTheColumn()
    {
        var columns = new[] { new TableColumn("ID", ColumnWidth.Fixed(6), TitleAlignment.Right) };
        var buffer = new CellBuffer(6, 3);

        new Table(columns, Rows(), Style.Default).Render(new Rect(0, 0, 6, 3), buffer);

        // "ID" is 2 wide in a 6-wide column right-aligned -> starts at column 4.
        Assert.Equal('I', buffer[4, 0].Rune.Value);
        Assert.Equal('D', buffer[5, 0].Rune.Value);
    }

    [Fact]
    public void Render_HeaderCenterAlignment_PadsEquallyOnBothSides()
    {
        var columns = new[] { new TableColumn("ID", ColumnWidth.Fixed(6), TitleAlignment.Center) };
        var buffer = new CellBuffer(6, 3);

        new Table(columns, Rows(), Style.Default).Render(new Rect(0, 0, 6, 3), buffer);

        // (6-2)/2 = 2 columns of left padding before "ID" begins.
        Assert.Equal('I', buffer[2, 0].Rune.Value);
        Assert.Equal('D', buffer[3, 0].Rune.Value);
    }

    [Fact]
    public void Render_SelectedIndex_AppliesSelectedStyleToThatRowOnly()
    {
        var columns = new[] { new TableColumn("V", ColumnWidth.Fixed(4)) };
        var rows = Rows("a", "b", "c");
        var buffer = new CellBuffer(4, 5);
        var selectedStyle = new Style(Background: new Color(255, 0, 0));

        new Table(columns, rows, Style.Default, selectedIndex: 1, selectedStyle: selectedStyle).Render(new Rect(0, 0, 4, 5), buffer);

        // Row layout: y=0 header, y=1 divider (always drawn, bordered or not), then data rows
        // "a"/"b"/"c" at y=2/3/4 — so the selected row ("b", index 1) lands on y=3.
        Assert.Equal(selectedStyle.Background, buffer[0, 3].Style.Background);
        Assert.NotEqual(selectedStyle.Background, buffer[0, 2].Style.Background);
        Assert.NotEqual(selectedStyle.Background, buffer[0, 4].Style.Background);
    }

    [Fact]
    public void Render_ScrollOffsetBeyondRowCount_ClampsToRowCountMinusDataHeight()
    {
        var columns = new[] { new TableColumn("V", ColumnWidth.Fixed(4)) };
        var rows = Rows("0", "1", "2", "3", "4");
        var buffer = new CellBuffer(4, 4); // header + divider + 2 data rows visible
        var state = new ViewportState(Offset: 999);

        new Table(columns, rows, Style.Default, state: state).Render(new Rect(0, 0, 4, 4), buffer);

        // dataHeight=2, so the max offset is rows.Count(5) - dataHeight(2) = 3, showing "3"/"4"
        // rather than trying to show 999 (which would render nothing).
        Assert.Equal('3', buffer[0, 2].Rune.Value);
        Assert.Equal('4', buffer[0, 3].Rune.Value);
    }

    [Fact]
    public void Render_ScrollOffset_SkipsThatManyRowsFromTheTop()
    {
        var columns = new[] { new TableColumn("V", ColumnWidth.Fixed(4)) };
        var rows = Rows("0", "1", "2", "3", "4");
        var buffer = new CellBuffer(4, 4); // header + divider + 2 data rows visible
        var state = new ViewportState(Offset: 2);

        new Table(columns, rows, Style.Default, state: state).Render(new Rect(0, 0, 4, 4), buffer);

        Assert.Equal('2', buffer[0, 2].Rune.Value);
        Assert.Equal('3', buffer[0, 3].Rune.Value);
    }

    [Fact]
    public void Render_EmptyColumns_DoesNotThrow()
    {
        var buffer = new CellBuffer(10, 5);

        var exception = Record.Exception(() =>
            new Table(Array.Empty<TableColumn>(), Rows(), Style.Default).Render(new Rect(0, 0, 10, 5), buffer));

        Assert.Null(exception);
    }

    [Fact]
    public void Render_BorderedOneRowHigh_DrawsOnlyTheTopBorder_AndNothingBelowIt()
    {
        // The top border takes the only row. The header must not be written one row below the area.
        var columns = new[] { new TableColumn("Name", ColumnWidth.Star()), new TableColumn("Qty", ColumnWidth.Fixed(4)) };
        var buffer = new CellBuffer(20, 3);
        for (var y = 0; y < buffer.Height; y++)
        for (var x = 0; x < buffer.Width; x++)
            buffer.SetCell(x, y, new Rune('X'), Style.Default);

        new Table(columns, Rows("a"), Style.Default, bordered: true).Render(new Rect(0, 0, 20, 1), buffer);

        Assert.Equal('╭', buffer[0, 0].Rune.Value);
        for (var x = 0; x < buffer.Width; x++)
            Assert.Equal('X', buffer[x, 1].Rune.Value);
    }
}
