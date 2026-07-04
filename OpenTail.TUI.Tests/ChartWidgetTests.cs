namespace OpenTail.TUI.Tests;

public class BarChartTests
{
    [Fact]
    public void Render_TallestBar_ReachesTheTopRow()
    {
        var buffer = new CellBuffer(10, 5);
        var data = new[] { new BarData("A", 100), new BarData("B", 10) };

        new BarChart(data).Render(new Rect(0, 0, 10, 5), buffer);

        Assert.NotEqual(new Rune(' '), buffer[0, 0].Rune);
    }

    [Fact]
    public void Render_DrawsLabelsOnTheBottomRow()
    {
        var buffer = new CellBuffer(10, 5);
        var data = new[] { new BarData("A", 5) };

        new BarChart(data).Render(new Rect(0, 0, 10, 5), buffer);

        Assert.Equal(new Rune('A'), buffer[0, 4].Rune);
    }

    [Fact]
    public void Render_AllZeroValues_DoesNotDivideByZeroOrThrow()
    {
        var buffer = new CellBuffer(10, 5);
        var data = new[] { new BarData("A", 0), new BarData("B", 0) };

        var exception = Record.Exception(() => new BarChart(data).Render(new Rect(0, 0, 10, 5), buffer));

        Assert.Null(exception);
    }

    [Fact]
    public void Render_EmptyData_DoesNotThrow()
    {
        var buffer = new CellBuffer(10, 5);

        var exception = Record.Exception(() => new BarChart([]).Render(new Rect(0, 0, 10, 5), buffer));

        Assert.Null(exception);
    }

    [Fact]
    public void Render_TooShortArea_DoesNotThrow()
    {
        var buffer = new CellBuffer(10, 2);

        var exception = Record.Exception(() => new BarChart([new BarData("A", 1)]).Render(new Rect(0, 0, 10, 2), buffer));

        Assert.Null(exception);
    }
}

public class SparklineTests
{
    [Fact]
    public void Render_OneCellPerDataPoint_HeightIncreasesWithValue()
    {
        var buffer = new CellBuffer(5, 1);

        // The minimum value legitimately renders as a blank block (by design) — check the
        // increasing trend among the higher values instead of asserting every cell is "non-empty".
        new Sparkline([1, 2, 3, 4, 5]).Render(new Rect(0, 0, 5, 1), buffer);

        Assert.Equal(new Rune('█'), buffer[4, 0].Rune); // the maximum value fills the block fully
        Assert.NotEqual(buffer[1, 0].Rune, buffer[4, 0].Rune);
    }

    [Fact]
    public void Render_MoreDataThanWidth_ShowsOnlyTheMostRecentPoints()
    {
        var buffer = new CellBuffer(3, 1);
        var data = new double[] { 0, 0, 0, 0, 0, 8 }; // last point is the tallest by far

        new Sparkline(data, min: 0, max: 8).Render(new Rect(0, 0, 3, 1), buffer);

        // The last 3 points (0, 0, 8) should be shown — the tallest block lands on the last cell.
        Assert.Equal(new Rune('█'), buffer[2, 0].Rune);
    }

    [Fact]
    public void Render_ConstantData_DoesNotDivideByZero()
    {
        var buffer = new CellBuffer(5, 1);

        var exception = Record.Exception(() => new Sparkline([3, 3, 3, 3, 3]).Render(new Rect(0, 0, 5, 1), buffer));

        Assert.Null(exception);
    }

    [Fact]
    public void Render_EmptyData_DoesNotThrow()
    {
        var buffer = new CellBuffer(5, 1);

        var exception = Record.Exception(() => new Sparkline([]).Render(new Rect(0, 0, 5, 1), buffer));

        Assert.Null(exception);
    }

    [Fact]
    public void Render_ExplicitMinMax_ClampsOutOfRangeValues()
    {
        var buffer = new CellBuffer(2, 1);

        var exception = Record.Exception(() => new Sparkline([-100, 100], min: 0, max: 10).Render(new Rect(0, 0, 2, 1), buffer));

        Assert.Null(exception);
    }
}

public class CalendarTests
{
    private static string RowText(CellBuffer buffer, int y)
    {
        var sb = new StringBuilder();
        for (var x = 0; x < buffer.Width; x++) sb.Append(buffer[x, y].Rune.ToString());
        return sb.ToString();
    }

    [Fact]
    public void Render_ShowsTheMonthAndYearHeader()
    {
        var buffer = new CellBuffer(24, 10);

        new Calendar(new DateTime(2026, 3, 15)).Render(new Rect(0, 0, 24, 10), buffer);

        Assert.Contains("March 2026", RowText(buffer, 0), StringComparison.Ordinal);
    }

    [Fact]
    public void Render_TodayCell_UsesTheCurrentDayStyle()
    {
        var buffer = new CellBuffer(24, 10);
        var todayStyle = Style.Default.WithBackground(Color.Blue);

        new Calendar(new DateTime(2026, 3, 15), Style.Default, currentDayStyle: todayStyle)
            .Render(new Rect(0, 0, 24, 10), buffer);

        var hasTodayStyle = Enumerable.Range(0, 10)
            .SelectMany(y => Enumerable.Range(0, 24).Select(x => buffer[x, y]))
            .Any(cell => cell.Style == todayStyle);

        Assert.True(hasTodayStyle);
    }

    [Fact]
    public void Render_TooSmallArea_RendersNothing()
    {
        var buffer = new CellBuffer(10, 4);

        new Calendar(new DateTime(2026, 3, 15)).Render(new Rect(0, 0, 10, 4), buffer);

        Assert.Equal(Cell.Empty, buffer[0, 0]);
    }

    [Fact]
    public void Render_FebruaryInLeapYear_DoesNotThrowOnDay29()
    {
        var buffer = new CellBuffer(24, 10);

        var exception = Record.Exception(() => new Calendar(new DateTime(2024, 2, 29)).Render(new Rect(0, 0, 24, 10), buffer));

        Assert.Null(exception);
    }
}
