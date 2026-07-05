namespace OpenTail.TUI.Tests;

/// <summary>Tests for the actual <see cref="GridLayout"/> class — not to be confused with
/// GridLayoutTests.cs, which (despite its name) exercises plain <see cref="Layout"/>.</summary>
public class GridLayoutSplitTests
{
    [Fact]
    public void Split_NoRowsOrColumns_ReturnsAnEmptyGrid()
    {
        var result = new GridLayout().Split(new Rect(0, 0, 100, 100));

        Assert.Equal(0, result.GetLength(0));
        Assert.Equal(0, result.GetLength(1));
    }

    [Fact]
    public void Split_UniformGrid_ProducesEvenlySizedCells()
    {
        var grid = new GridLayout()
            .AddRows([new Constraint.Fill(), new Constraint.Fill()])
            .AddColumns([new Constraint.Fill(), new Constraint.Fill()]);

        var cells = grid.Split(new Rect(0, 0, 20, 10));

        Assert.Equal(new Rect(0, 0, 10, 5), cells[0, 0]);
        Assert.Equal(new Rect(10, 0, 10, 5), cells[0, 1]);
        Assert.Equal(new Rect(0, 5, 10, 5), cells[1, 0]);
        Assert.Equal(new Rect(10, 5, 10, 5), cells[1, 1]);
    }

    [Fact]
    public void Split_MixedConstraints_RespectsFixedRowsAndColumns()
    {
        var grid = new GridLayout()
            .AddRow(new Constraint.Length(2))
            .AddRow(new Constraint.Fill())
            .AddColumn(new Constraint.Length(5))
            .AddColumn(new Constraint.Fill());

        var cells = grid.Split(new Rect(0, 0, 25, 12));

        Assert.Equal(2, cells[0, 0].Height);
        Assert.Equal(5, cells[0, 0].Width);
        Assert.Equal(10, cells[1, 1].Height);
        Assert.Equal(20, cells[0, 1].Width);
    }

    [Fact]
    public void Split_CellsTileTheFullAreaWithoutGapsOrOverlap()
    {
        var grid = new GridLayout()
            .AddRows([new Constraint.Fill(1), new Constraint.Fill(2)])
            .AddColumns([new Constraint.Fill(1), new Constraint.Fill(1), new Constraint.Fill(1)]);

        var area = new Rect(3, 3, 30, 15);
        var cells = grid.Split(area);

        // Every cell in a given row shares the same Y/Height; every cell in a given column
        // shares the same X/Width — and the last column/row reaches the area's far edge.
        for (var r = 0; r < 2; r++)
        for (var c = 0; c < 3; c++)
        {
            Assert.Equal(cells[r, 0].Y, cells[r, c].Y);
            Assert.Equal(cells[0, c].X, cells[r, c].X);
        }

        Assert.Equal(area.Right, cells[0, 2].Right);
        Assert.Equal(area.Bottom, cells[1, 0].Bottom);
    }

    [Fact]
    public void AddRow_ReturnsThisForFluentChaining()
    {
        var grid = new GridLayout();

        var result = grid.AddRow(new Constraint.Fill()).AddColumn(new Constraint.Fill());

        Assert.Same(grid, result);
    }
}
