namespace OpenTail.TUI.Tests;

public class PastePreviewTests
{
    [Fact]
    public void FromText_NormalizesLineEndingsAndCountsLogicalLines()
    {
        var summary = PasteSummary.FromText("one\r\ntwo\rthree\n");

        Assert.Equal("one\ntwo\nthree\n", summary.Text);
        Assert.Equal(3, summary.LineCount);
        Assert.True(summary.HasTrailingNewLine);
    }

    [Fact]
    public void FromText_EmptyTextHasNoLines()
    {
        var summary = PasteSummary.FromText(null);

        Assert.Equal(string.Empty, summary.Text);
        Assert.Equal(0, summary.LineCount);
        Assert.Equal(0, summary.CharacterCount);
        Assert.False(summary.HasTrailingNewLine);
    }

    [Fact]
    public void TakeRows_RespectsRequestedLimit()
    {
        var summary = PasteSummary.FromText("one\ntwo\nthree");

        Assert.Equal(["one", "two"], summary.TakeRows(2));
        Assert.Empty(summary.TakeRows(0));
    }

    [Fact]
    public void MeasureHeight_IncludesOverflowDisclosure()
    {
        var summary = PasteSummary.FromText("one\ntwo\nthree");

        Assert.Equal(4, PastePreview.MeasureHeight(summary, previewRowLimit: 2));
    }

    [Fact]
    public void Render_ShowsHeaderPreviewAndRemainingCount()
    {
        var buffer = new CellBuffer(26, 4);

        new PastePreview(PasteSummary.FromText("alpha\nbeta\ngamma"), Theme.Dark, previewRowLimit: 2)
            .Render(new Rect(0, 0, 26, 4), buffer);

        var rows = ToRows(buffer);
        Assert.StartsWith("Paste: 3 lines", rows[0]);
        Assert.StartsWith("│ alpha", rows[1]);
        Assert.StartsWith("│ beta", rows[2]);
        Assert.StartsWith("… 1 more line", rows[3]);
    }

    [Fact]
    public void Render_EmptyPasteShowsSingleLineStatus()
    {
        var buffer = new CellBuffer(16, 2);

        new PastePreview(PasteSummary.FromText(""), Theme.Dark)
            .Render(new Rect(0, 0, 16, 2), buffer);

        Assert.StartsWith("Paste: empty", ToRows(buffer)[0]);
    }

    [Fact]
    public void Render_NarrowAreaDoesNotThrow()
    {
        var buffer = new CellBuffer(1, 2);

        var exception = Record.Exception(() =>
            new PastePreview(PasteSummary.FromText("alpha"), Theme.Dark)
                .Render(new Rect(0, 0, 1, 2), buffer));

        Assert.Null(exception);
    }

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
}
