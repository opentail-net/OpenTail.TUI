namespace OpenTail.TUI.Tests;

public class FindingListTests
{
    private static string[] ToRows(CellBuffer buffer)
    {
        var rows = new string[buffer.Height];
        for (var y = 0; y < buffer.Height; y++)
        {
            var sb = new StringBuilder();
            for (var x = 0; x < buffer.Width; x++)
            {
                var cell = buffer[x, y];
                if (cell.Rune == TextWidth.WideContinuation)
                    continue;

                sb.Append(cell.Rune.ToString());
            }

            rows[y] = sb.ToString();
        }

        return rows;
    }

    [Fact]
    public void Render_ShowsSeverityMessageAndLocation()
    {
        var buffer = new CellBuffer(50, 2);
        var theme = Theme.Dark;

        new FindingList(
            [new FindingItem("Null path can throw", FindingSeverity.Error, "File.cs", 42, "OT001")],
            selectedIndex: 0,
            theme)
            .Render(new Rect(0, 0, 50, 2), buffer);

        var row = ToRows(buffer)[0];
        Assert.StartsWith("×", row);
        Assert.Contains("Null path can throw", row, StringComparison.Ordinal);
        Assert.EndsWith("File.cs:42 OT001", row);
        Assert.Equal(theme.Highlight, buffer[0, 0].Style);
    }

    [Fact]
    public void Render_TruncatesMessageToLeaveRoomForLocation()
    {
        var buffer = new CellBuffer(24, 1);

        new FindingList(
            [new FindingItem("This message is much too long for the row", FindingSeverity.Warning, "A.cs", 7)],
            selectedIndex: 99,
            Theme.Dark)
            .Render(new Rect(0, 0, 24, 1), buffer);

        var row = ToRows(buffer)[0];
        Assert.Contains("…", row, StringComparison.Ordinal);
        Assert.EndsWith("A.cs:7", row);
    }

    [Fact]
    public void Render_LocationTooWideDoesNotEraseMessage()
    {
        var buffer = new CellBuffer(16, 1);

        new FindingList(
            [new FindingItem("Important message", FindingSeverity.Warning, "Very/Long/Path/File.cs", 1234, "RULE999")],
            selectedIndex: 0,
            Theme.Dark)
            .Render(new Rect(0, 0, 16, 1), buffer);

        var row = ToRows(buffer)[0];
        Assert.Contains("Important", row, StringComparison.Ordinal);
    }

    [Fact]
    public void HitTest_ReturnsVisibleFindingIndexOnly()
    {
        var area = new Rect(0, 10, 40, 2);

        Assert.Null(FindingList.HitTest(area, itemCount: 3, selectedIndex: 0, clickY: 9));
        Assert.Equal(0, FindingList.HitTest(area, itemCount: 3, selectedIndex: 0, clickY: 10));
        Assert.Equal(1, FindingList.HitTest(area, itemCount: 3, selectedIndex: 0, clickY: 11));
        Assert.Null(FindingList.HitTest(area, itemCount: 3, selectedIndex: 0, clickY: 12));
    }

    [Fact]
    public void HitTest_RejectsClicksOutsideHorizontalBounds()
    {
        var area = new Rect(5, 10, 40, 2);

        Assert.Equal(0, FindingList.HitTest(area, itemCount: 3, selectedIndex: 0, clickX: 5, clickY: 10));
        Assert.Null(FindingList.HitTest(area, itemCount: 3, selectedIndex: 0, clickX: 4, clickY: 10));
        Assert.Null(FindingList.HitTest(area, itemCount: 3, selectedIndex: 0, clickX: 45, clickY: 10));
    }

    [Fact]
    public void Render_CentersVisibleWindowOnSelection()
    {
        var buffer = new CellBuffer(20, 3);

        new FindingList(
            Enumerable.Range(0, 8)
                .Select(i => new FindingItem($"finding {i}", FindingSeverity.Info))
                .ToArray(),
            selectedIndex: 6,
            Theme.Dark)
            .Render(new Rect(0, 0, 20, 3), buffer);

        var rows = ToRows(buffer);
        Assert.Contains("finding 5", rows[0], StringComparison.Ordinal);
        Assert.Contains("finding 6", rows[1], StringComparison.Ordinal);
        Assert.Contains("finding 7", rows[2], StringComparison.Ordinal);
        Assert.Equal(6, FindingList.HitTest(new Rect(0, 0, 20, 3), itemCount: 8, selectedIndex: 6, clickY: 1));
    }

    [Fact]
    public void Summarize_CountsSeverities()
    {
        var summary = FindingList.Summarize(
        [
            new FindingItem("a", FindingSeverity.Error),
            new FindingItem("b", FindingSeverity.Warning),
            new FindingItem("c", FindingSeverity.Warning),
            new FindingItem("d", FindingSeverity.Info),
        ]);

        Assert.Equal(1, summary.Errors);
        Assert.Equal(2, summary.Warnings);
        Assert.Equal(1, summary.Info);
        Assert.Equal(4, summary.Total);
        Assert.True(summary.HasErrors);
    }
}
