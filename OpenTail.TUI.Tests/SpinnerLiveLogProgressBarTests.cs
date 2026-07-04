namespace OpenTail.TUI.Tests;

public class SpinnerTests
{
    [Theory]
    [InlineData(0, '⠋')]
    [InlineData(1, '⠙')]
    [InlineData(9, '⠏')]
    [InlineData(10, '⠋')] // wraps back to frame 0
    public void Render_CyclesThroughFramesByIndex(int frame, char expected)
    {
        var buffer = new CellBuffer(1, 1);

        new Spinner(frame, Style.Default).Render(new Rect(0, 0, 1, 1), buffer);

        Assert.Equal(new Rune(expected), buffer[0, 0].Rune);
    }

    [Fact]
    public void Render_NegativeFrame_WrapsIntoAValidPositiveIndexRatherThanThrowing()
    {
        var buffer = new CellBuffer(1, 1);

        var exception = Record.Exception(() => new Spinner(-1, Style.Default).Render(new Rect(0, 0, 1, 1), buffer));

        Assert.Null(exception);
        Assert.NotEqual(Cell.Empty.Rune, buffer[0, 0].Rune);
    }

    [Fact]
    public void Render_ZeroSizedArea_DoesNotThrow()
    {
        var buffer = new CellBuffer(1, 1);

        var exception = Record.Exception(() => new Spinner(0, Style.Default).Render(new Rect(0, 0, 0, 0), buffer));

        Assert.Null(exception);
    }
}

public class LiveLogTests
{
    private static string[] ToRows(CellBuffer buffer)
    {
        var rows = new string[buffer.Height];
        for (var y = 0; y < buffer.Height; y++)
        {
            var sb = new StringBuilder();
            for (var x = 0; x < buffer.Width; x++) sb.Append(buffer[x, y].Rune.ToString());
            rows[y] = sb.ToString();
        }
        return rows;
    }

    [Fact]
    public void Render_MoreLinesThanHeight_ShowsOnlyTheMostRecentTail()
    {
        var lines = Enumerable.Range(0, 20).Select(i => $"line{i}").ToArray();
        var buffer = new CellBuffer(20, 3);

        new LiveLog(lines, (i, line) => (line, Style.Default)).Render(new Rect(0, 0, 20, 3), buffer);

        var rows = ToRows(buffer);
        Assert.Contains("line17", rows[0], StringComparison.Ordinal);
        Assert.Contains("line19", rows[2], StringComparison.Ordinal);
    }

    [Fact]
    public void Render_FormatterTransformsEachLinesTextAndStyle()
    {
        var buffer = new CellBuffer(20, 1);
        var loudStyle = Style.Default.WithBold();

        new LiveLog(["quiet"], (i, line) => (line.ToUpperInvariant(), loudStyle)).Render(new Rect(0, 0, 20, 1), buffer);

        Assert.StartsWith("QUIET", ToRows(buffer)[0]);
        Assert.Equal(loudStyle, buffer[0, 0].Style);
    }

    [Fact]
    public void Render_PinnedBottomLine_OccupiesTheLastRowAndShrinksTheLogArea()
    {
        var lines = new[] { "a", "b", "c" };
        var buffer = new CellBuffer(20, 2);

        new LiveLog(lines, (i, line) => (line, Style.Default), pinnedBottomLine: "STATUS").Render(new Rect(0, 0, 20, 2), buffer);

        var rows = ToRows(buffer);
        Assert.Contains("STATUS", rows[1], StringComparison.Ordinal);
        Assert.Contains("c", rows[0], StringComparison.Ordinal); // only 1 row left for log lines — shows the most recent
    }

    [Fact]
    public void Render_PinnedBottomLine_UsesItsOwnStyle()
    {
        var buffer = new CellBuffer(20, 2);
        var pinnedStyle = Style.Default.WithForeground(Color.Yellow);

        new LiveLog(["a"], (i, line) => (line, Style.Default), pinnedBottomLine: "STATUS", pinnedBottomStyle: pinnedStyle)
            .Render(new Rect(0, 0, 20, 2), buffer);

        Assert.Equal(pinnedStyle, buffer[0, 1].Style);
    }

    [Fact]
    public void Render_EmptyLines_DoesNotThrow()
    {
        var buffer = new CellBuffer(20, 3);

        var exception = Record.Exception(() => new LiveLog([], (i, line) => (line, Style.Default)).Render(new Rect(0, 0, 20, 3), buffer));

        Assert.Null(exception);
    }
}

public class ProgressBarLabelTests
{
    private static string RowText(CellBuffer buffer, int y = 0)
    {
        var sb = new StringBuilder();
        for (var x = 0; x < buffer.Width; x++) sb.Append(buffer[x, y].Rune.ToString());
        return sb.ToString();
    }

    [Fact]
    public void WithLabel_Left_PlacesLabelAtTheStart()
    {
        var buffer = new CellBuffer(20, 1);

        new ProgressBar(0.5, Style.Default, Style.Default).WithLabel("50%", ProgressLabelMode.Left).Render(new Rect(0, 0, 20, 1), buffer);

        Assert.StartsWith("50%", RowText(buffer));
    }

    [Fact]
    public void WithLabel_Right_PlacesLabelAtTheEnd()
    {
        var buffer = new CellBuffer(20, 1);

        new ProgressBar(0.5, Style.Default, Style.Default).WithLabel("50%", ProgressLabelMode.Right).Render(new Rect(0, 0, 20, 1), buffer);

        Assert.EndsWith("50%", RowText(buffer));
    }

    [Fact]
    public void WithLabel_Center_PlacesLabelInTheMiddle()
    {
        var buffer = new CellBuffer(20, 1);

        new ProgressBar(0.5, Style.Default, Style.Default).WithLabel("50%").Render(new Rect(0, 0, 20, 1), buffer);

        var row = RowText(buffer);
        var start = row.IndexOf("50%", StringComparison.Ordinal);
        Assert.InRange(start, 8, 9);
    }

    [Fact]
    public void WithLabel_None_DrawsNoLabelText()
    {
        var buffer = new CellBuffer(10, 1);

        new ProgressBar(0.5, Style.Default.WithForeground(Color.Green), Style.Default.WithForeground(Color.DarkGray))
            .WithLabel("50%", ProgressLabelMode.None)
            .Render(new Rect(0, 0, 10, 1), buffer);

        Assert.DoesNotContain('5', RowText(buffer));
    }

    [Fact]
    public void WithLabel_WiderThanArea_IsSkippedRatherThanOverflowing()
    {
        var buffer = new CellBuffer(5, 1);

        var exception = Record.Exception(() =>
            new ProgressBar(0.5, Style.Default, Style.Default).WithLabel("this label is way too long").Render(new Rect(0, 0, 5, 1), buffer));

        Assert.Null(exception);
    }
}
