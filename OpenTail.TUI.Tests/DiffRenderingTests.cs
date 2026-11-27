namespace OpenTail.TUI.Tests;

public class DiffRenderingTests
{
    private static string RowText(CellBuffer buffer, int y)
    {
        var sb = new StringBuilder();
        for (var x = 0; x < buffer.Width; x++)
        {
            var cell = buffer[x, y];
            if (cell.Rune == TextWidth.WideContinuation)
                continue;

            sb.Append(cell.Rune.ToString());
        }

        return sb.ToString();
    }

    private static List<DiffLine> Added(int count)
    {
        var lines = new List<DiffLine>();
        for (var i = 1; i <= count; i++)
            lines.Add(new DiffLine(DiffLineKind.Added, "+line " + i, null, i));
        return lines;
    }

    /// <summary>A removed line, <paramref name="run"/> unchanged lines, then an added line.</summary>
    private static List<DiffLine> ChangeAroundRun(int run)
    {
        var lines = new List<DiffLine> { new(DiffLineKind.Removed, "-old", 1, null) };
        for (var i = 0; i < run; i++)
            lines.Add(new DiffLine(DiffLineKind.Context, " ctx " + i, i + 2, i + 1));
        lines.Add(new DiffLine(DiffLineKind.Added, "+new", null, run + 1));
        return lines;
    }

    [Fact]
    public void DefaultOptions_DrawEveryLineWithoutTint()
    {
        var block = new DiffBlock(Added(3), Theme.Dark);
        var buffer = new CellBuffer(30, 3);

        block.Render(new Rect(0, 0, 30, 3), buffer);

        Assert.Equal(3, block.RowCount);
        Assert.Contains("+line 2", RowText(buffer, 1), StringComparison.Ordinal);
        Assert.Null(buffer[25, 0].Style.Background);
    }

    [Fact]
    public void RowBackground_TintsWholeAddedRowEdgeToEdge()
    {
        var lines = new List<DiffLine>
        {
            new(DiffLineKind.Added, "+new", null, 1),
            new(DiffLineKind.Context, " same", 1, 2),
        };
        var block = new DiffBlock(lines, Theme.Dark, new DiffOptions(RowBackground: true));
        var buffer = new CellBuffer(30, 2);

        block.Render(new Rect(0, 0, 30, 2), buffer);

        var expected = DiffBlock.TintOf(Theme.Dark.Success.Foreground!.Value);
        for (var x = 0; x < 30; x++)
            Assert.Equal(expected, buffer[x, 0].Style.Background);
        for (var x = 0; x < 30; x++)
            Assert.Null(buffer[x, 1].Style.Background);
    }

    [Fact]
    public void RowBackground_RemovedAndAddedUseDifferentTints()
    {
        var lines = new List<DiffLine>
        {
            new(DiffLineKind.Removed, "-old", 1, null),
            new(DiffLineKind.Added, "+new", null, 1),
        };
        var block = new DiffBlock(lines, Theme.Dark, new DiffOptions(RowBackground: true));
        var buffer = new CellBuffer(20, 2);

        block.Render(new Rect(0, 0, 20, 2), buffer);

        Assert.NotEqual(buffer[15, 0].Style.Background, buffer[15, 1].Style.Background);
    }

    [Fact]
    public void RowBackground_ExplicitColoursOverrideTheDerivedOnes()
    {
        var lines = new List<DiffLine> { new(DiffLineKind.Added, "+new", null, 1) };
        var options = new DiffOptions(RowBackground: true, AddedBackground: new Color(1, 2, 3));
        var buffer = new CellBuffer(12, 1);

        new DiffBlock(lines, Theme.Dark, options).Render(new Rect(0, 0, 12, 1), buffer);

        Assert.Equal(new Color(1, 2, 3), buffer[11, 0].Style.Background);
    }

    [Fact]
    public void TintOf_IsDarkerThanItsAccentAndKeepsItsHue()
    {
        var tint = DiffBlock.TintOf(Color.Green);

        Assert.True(tint.G > tint.R && tint.G > tint.B, "a green accent keeps a green tint");
        Assert.True(tint.G < Color.Green.G, "the tint is darker than the accent");
    }

    [Fact]
    public void ContextFold_FoldsTheMiddleRunAndKeepsNeighbours()
    {
        var block = new DiffBlock(ChangeAroundRun(10), Theme.Dark,
            new DiffOptions(ShowLineNumbers: false, ContextLines: 2));
        var area = new Rect(0, 0, 40, 7);
        var buffer = new CellBuffer(40, 7);

        block.Render(area, buffer);

        Assert.Equal(7, block.RowCount);
        Assert.Contains("-old", RowText(buffer, 0), StringComparison.Ordinal);
        Assert.Contains(" ctx 0", RowText(buffer, 1), StringComparison.Ordinal);
        Assert.Contains(" ctx 1", RowText(buffer, 2), StringComparison.Ordinal);
        Assert.Contains("▸ 6 unchanged lines", RowText(buffer, 3), StringComparison.Ordinal);
        Assert.Contains(" ctx 8", RowText(buffer, 4), StringComparison.Ordinal);
        Assert.Contains(" ctx 9", RowText(buffer, 5), StringComparison.Ordinal);
        Assert.Contains("+new", RowText(buffer, 6), StringComparison.Ordinal);
        Assert.Equal(3, block.FoldAt(area, 3));
        Assert.Null(block.FoldAt(area, 2));
    }

    [Fact]
    public void ContextFold_LeadingAndTrailingRunsKeepOnlyTheLinesNextToTheChange()
    {
        var lines = new List<DiffLine>();
        for (var i = 0; i < 5; i++)
            lines.Add(new DiffLine(DiffLineKind.Context, " head " + i, i + 1, i + 1));
        lines.Add(new DiffLine(DiffLineKind.Added, "+mid", null, 6));
        for (var i = 0; i < 5; i++)
            lines.Add(new DiffLine(DiffLineKind.Context, " tail " + i, i + 7, i + 7));

        var block = new DiffBlock(lines, Theme.Dark, new DiffOptions(ShowLineNumbers: false, ContextLines: 2));
        var area = new Rect(0, 0, 40, 7);
        var buffer = new CellBuffer(40, 7);
        block.Render(area, buffer);

        Assert.Equal(7, block.RowCount);
        Assert.Contains("▸ 3 unchanged lines", RowText(buffer, 0), StringComparison.Ordinal);
        Assert.Contains(" head 3", RowText(buffer, 1), StringComparison.Ordinal);
        Assert.Contains(" head 4", RowText(buffer, 2), StringComparison.Ordinal);
        Assert.Contains("+mid", RowText(buffer, 3), StringComparison.Ordinal);
        Assert.Contains(" tail 0", RowText(buffer, 4), StringComparison.Ordinal);
        Assert.Contains(" tail 1", RowText(buffer, 5), StringComparison.Ordinal);
        Assert.Contains("▸ 3 unchanged lines", RowText(buffer, 6), StringComparison.Ordinal);
    }

    [Fact]
    public void ContextFold_ExpandedFoldShowsItsLinesAndMarksItOpen()
    {
        var options = new DiffOptions(ShowLineNumbers: false, ContextLines: 2, ExpandedFolds: new HashSet<int> { 3 });
        var block = new DiffBlock(ChangeAroundRun(10), Theme.Dark, options);
        var area = new Rect(0, 0, 40, 13);
        var buffer = new CellBuffer(40, 13);

        block.Render(area, buffer);

        Assert.Equal(13, block.RowCount);
        Assert.Contains("▾ 6 unchanged lines", RowText(buffer, 3), StringComparison.Ordinal);
        Assert.Contains(" ctx 2", RowText(buffer, 4), StringComparison.Ordinal);
        Assert.Equal(3, block.FoldAt(area, 3));
    }

    [Fact]
    public void ContextFold_ZeroContextFoldsEveryRunBetweenChanges()
    {
        var block = new DiffBlock(ChangeAroundRun(3), Theme.Dark,
            new DiffOptions(ShowLineNumbers: false, ContextLines: 0));

        Assert.Equal(3, block.RowCount);
    }

    [Fact]
    public void ContextFold_SingleHiddenLineIsSingular()
    {
        var block = new DiffBlock(ChangeAroundRun(1), Theme.Dark,
            new DiffOptions(ShowLineNumbers: false, ContextLines: 0));
        var buffer = new CellBuffer(40, 3);

        block.Render(new Rect(0, 0, 40, 3), buffer);

        Assert.Contains("▸ 1 unchanged line", RowText(buffer, 1), StringComparison.Ordinal);
    }

    [Fact]
    public void HeightCap_ShowsMaxRowsWithAMoreFooterThatIsClickable()
    {
        var block = new DiffBlock(Added(10), Theme.Dark, new DiffOptions(ShowLineNumbers: false, MaxRows: 4));
        var area = new Rect(0, 0, 40, 4);
        var buffer = new CellBuffer(40, 4);

        block.Render(area, buffer);

        Assert.Equal(4, block.RowCount);
        Assert.Contains("+line 3", RowText(buffer, 2), StringComparison.Ordinal);
        Assert.Contains("7 more rows", RowText(buffer, 3), StringComparison.Ordinal);
        Assert.True(block.IsMoreAt(area, 3));
        Assert.False(block.IsMoreAt(area, 2));
        Assert.Null(block.FoldAt(area, 3));
    }

    [Fact]
    public void HeightCap_ShowAllRowsLiftsTheCap()
    {
        var block = new DiffBlock(Added(10), Theme.Dark, new DiffOptions(MaxRows: 4, ShowAllRows: true));

        Assert.Equal(10, block.RowCount);
    }

    [Fact]
    public void HeightCap_OneRowIsTheFooterOnly()
    {
        var block = new DiffBlock(Added(10), Theme.Dark, new DiffOptions(ShowLineNumbers: false, MaxRows: 1));
        var buffer = new CellBuffer(40, 1);

        block.Render(new Rect(0, 0, 40, 1), buffer);

        Assert.Equal(1, block.RowCount);
        Assert.Contains("10 more rows", RowText(buffer, 0), StringComparison.Ordinal);
    }

    [Fact]
    public void Constructor_RejectsNegativeContextAndMaxRowsBelowOne()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new DiffBlock(Added(1), Theme.Dark, new DiffOptions(ContextLines: -1)));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new DiffBlock(Added(1), Theme.Dark, new DiffOptions(MaxRows: 0)));
    }

    [Fact]
    public void Describe_NamesAddedAndRemovedLines()
    {
        Assert.Equal("Added 9 lines", DiffBlock.Describe(new DiffSummary(9, 0, 1)));
        Assert.Equal("Added 1 line, removed 2 lines", DiffBlock.Describe(new DiffSummary(1, 2, 1)));
        Assert.Equal("removed 1 line", DiffBlock.Describe(new DiffSummary(0, 1, 1)));
        Assert.Equal("No changes", DiffBlock.Describe(new DiffSummary(0, 0, 0)));
    }

    [Fact]
    public void Render_ZeroSizedAreaDrawsNothingAndDoesNotThrow()
    {
        var buffer = new CellBuffer(10, 3);

        new DiffBlock(Added(3), Theme.Dark, new DiffOptions(RowBackground: true, MaxRows: 2))
            .Render(new Rect(0, 0, 0, 0), buffer);

        Assert.Null(buffer[0, 0].Style.Background);
    }

    [Fact]
    public void FoldedText_CollapsedShowsItsLimitWithAFooterThatIsClickable()
    {
        var lines = Enumerable.Range(0, 10).Select(i => "line" + i).ToList();
        var text = new FoldedText(lines, maxLines: 4, expanded: false);
        var area = new Rect(0, 0, 30, 4);
        var buffer = new CellBuffer(30, 4);

        text.Render(area, buffer);

        Assert.True(text.IsFolded);
        Assert.Equal(4, text.RowCount);
        Assert.Contains("line0", RowText(buffer, 0), StringComparison.Ordinal);
        Assert.Contains("line2", RowText(buffer, 2), StringComparison.Ordinal);
        Assert.DoesNotContain("line3", RowText(buffer, 2), StringComparison.Ordinal);
        Assert.Contains("… +7 lines", RowText(buffer, 3), StringComparison.Ordinal);
        Assert.True(text.IsFooterAt(area, 3));
        Assert.False(text.IsFooterAt(area, 2));
    }

    [Fact]
    public void FoldedText_ExpandedShowsEveryLine()
    {
        var lines = Enumerable.Range(0, 10).Select(i => "line" + i).ToList();
        var text = new FoldedText(lines, maxLines: 4, expanded: true);
        var area = new Rect(0, 0, 30, 10);
        var buffer = new CellBuffer(30, 10);

        text.Render(area, buffer);

        Assert.False(text.IsFolded);
        Assert.Equal(10, text.RowCount);
        Assert.Contains("line9", RowText(buffer, 9), StringComparison.Ordinal);
        Assert.False(text.IsFooterAt(area, 3));
    }

    [Fact]
    public void FoldedText_ShortTextIsNeverFolded()
    {
        var text = new FoldedText(["one", "two"], maxLines: 4, expanded: false);

        Assert.False(text.IsFolded);
        Assert.Equal(2, text.RowCount);
        Assert.False(text.IsFooterAt(new Rect(0, 0, 30, 4), 3));
    }

    [Fact]
    public void FoldedText_OneRowLimitIsTheFooterOnly()
    {
        var lines = Enumerable.Range(0, 10).Select(i => "line" + i).ToList();
        var text = new FoldedText(lines, maxLines: 1, expanded: false);
        var buffer = new CellBuffer(30, 1);

        text.Render(new Rect(0, 0, 30, 1), buffer);

        Assert.Equal(1, text.RowCount);
        Assert.Contains("… +10 lines", RowText(buffer, 0), StringComparison.Ordinal);
        Assert.True(text.IsFooterAt(new Rect(0, 0, 30, 1), 0));
    }

    [Fact]
    public void FoldedText_RejectsALimitBelowOne()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new FoldedText(["a"], maxLines: 0, expanded: false));
    }
}
