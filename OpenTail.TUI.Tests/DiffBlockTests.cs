namespace OpenTail.TUI.Tests;

public class DiffBlockTests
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
    public void ParseUnified_ClassifiesCommonDiffLinesAndLineNumbers()
    {
        var lines = DiffBlock.ParseUnified("""
diff --git a/a.cs b/a.cs
--- a/a.cs
+++ b/a.cs
@@ -10,2 +10,3 @@
 context
-old
+new
+another
""");

        Assert.Equal(DiffLineKind.Header, lines[0].Kind);
        Assert.Equal(DiffLineKind.Hunk, lines[3].Kind);
        Assert.Equal(new DiffLine(DiffLineKind.Context, " context", 10, 10), lines[4]);
        Assert.Equal(new DiffLine(DiffLineKind.Removed, "-old", 11, null), lines[5]);
        Assert.Equal(new DiffLine(DiffLineKind.Added, "+new", null, 11), lines[6]);
        Assert.Equal(new DiffLine(DiffLineKind.Added, "+another", null, 12), lines[7]);
    }

    [Fact]
    public void Summarize_CountsChangesAndHunks()
    {
        var summary = DiffBlock.Summarize(
        [
            new DiffLine(DiffLineKind.Hunk, "@@"),
            new DiffLine(DiffLineKind.Added, "+a"),
            new DiffLine(DiffLineKind.Added, "+b"),
            new DiffLine(DiffLineKind.Removed, "-c"),
        ]);

        Assert.Equal(2, summary.Added);
        Assert.Equal(1, summary.Removed);
        Assert.Equal(1, summary.Hunks);
        Assert.Equal(3, summary.Changed);
    }

    [Fact]
    public void ParseUnified_DoesNotCreateExtraContextLineForTrailingNewline()
    {
        var lines = DiffBlock.ParseUnified("@@ -1 +1 @@\n-old\n+new\n");

        Assert.Equal(3, lines.Count);
        Assert.Equal(DiffLineKind.Added, lines[^1].Kind);
    }

    [Fact]
    public void ParseUnified_NoNewlineMarkerDoesNotAdvanceLineNumbers()
    {
        var lines = DiffBlock.ParseUnified("@@ -1 +1 @@\n-old\n\\ No newline at end of file\n+new");

        Assert.Equal(DiffLineKind.Header, lines[2].Kind);
        Assert.Equal(new DiffLine(DiffLineKind.Added, "+new", null, 1), lines[3]);
    }

    [Fact]
    public void Render_StylesAddedRemovedAndHunkLines()
    {
        var buffer = new CellBuffer(40, 3);
        var theme = Theme.Dark;

        new DiffBlock(
            [
                new DiffLine(DiffLineKind.Hunk, "@@ -1 +1 @@", 1, 1),
                new DiffLine(DiffLineKind.Removed, "-old", 1, null),
                new DiffLine(DiffLineKind.Added, "+new", null, 1),
            ],
            theme)
            .Render(new Rect(0, 0, 40, 3), buffer);

        var rows = ToRows(buffer);
        Assert.Contains("@@ -1 +1 @@", rows[0], StringComparison.Ordinal);
        Assert.Contains("-old", rows[1], StringComparison.Ordinal);
        Assert.Contains("+new", rows[2], StringComparison.Ordinal);
        Assert.Equal(theme.Primary.WithBold(), buffer[4, 0].Style);
        Assert.Equal(theme.Error, buffer[4, 1].Style);
        Assert.Equal(theme.Success, buffer[4, 2].Style);
    }

    [Fact]
    public void Render_CanHideLineNumbers()
    {
        var buffer = new CellBuffer(20, 1);

        new DiffBlock(
            [new DiffLine(DiffLineKind.Added, "+new", null, 12)],
            Theme.Dark,
            showLineNumbers: false)
            .Render(new Rect(0, 0, 20, 1), buffer);

        Assert.StartsWith("+new", ToRows(buffer)[0]);
    }

    [Fact]
    public void Render_TruncatesLongLinesWithinArea()
    {
        var buffer = new CellBuffer(12, 1);

        new DiffBlock(
            [new DiffLine(DiffLineKind.Context, "this line is far too long", 1, 1)],
            Theme.Dark)
            .Render(new Rect(0, 0, 12, 1), buffer);

        var row = ToRows(buffer)[0];
        Assert.Contains("…", row, StringComparison.Ordinal);
        Assert.Equal(12, row.Length);
    }

    [Fact]
    public void HitTest_ReturnsVisibleLineIndexAndRejectsOutsideBounds()
    {
        var area = new Rect(5, 10, 20, 2);

        Assert.Equal(0, DiffBlock.HitTest(area, lineCount: 3, clickX: 5, clickY: 10));
        Assert.Equal(1, DiffBlock.HitTest(area, lineCount: 3, clickX: 24, clickY: 11));
        Assert.Null(DiffBlock.HitTest(area, lineCount: 3, clickX: 4, clickY: 10));
        Assert.Null(DiffBlock.HitTest(area, lineCount: 3, clickX: 25, clickY: 10));
        Assert.Null(DiffBlock.HitTest(area, lineCount: 3, clickX: 5, clickY: 12));
    }
}
