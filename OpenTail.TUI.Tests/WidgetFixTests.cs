namespace OpenTail.TUI.Tests;

// Regression tests for the crash and correctness fixes from the second review of the widgets.
// Each test pins one corrected behaviour so the defect cannot come back unnoticed.
public class WidgetFixTests
{
    private static string Row(CellBuffer buffer, int y = 0)
    {
        var sb = new StringBuilder();
        for (var x = 0; x < buffer.Width; x++)
            sb.Append(buffer[x, y].Rune.ToString());
        return sb.ToString();
    }

    private static KeyMsg Key(ConsoleKey key, char ch = '\0') => new(key, ch, false, false, false);

    // ---- TextArea ----------------------------------------------------------------------------

    [Fact]
    public void TextArea_CursorAtStartWhenTextBeginsWithNewline_Renders()
    {
        var buffer = new CellBuffer(10, 3);

        new TextArea(new TextAreaState("\nx", 0), Style.Default, Style.Default).Render(new Rect(0, 0, 10, 3), buffer);

        Assert.Equal(new Rune(' '), buffer[0, 0].Rune);
    }

    [Fact]
    public void TextArea_LeftArrowToStartOfText_ThenRenders()
    {
        var moved = new TextAreaState("\nx", 1).HandleKey(Key(ConsoleKey.LeftArrow));
        var buffer = new CellBuffer(10, 3);

        new TextArea(moved, Style.Default, Style.Default).Render(new Rect(0, 0, 10, 3), buffer);

        Assert.Equal(0, moved.Cursor);
    }

    // ---- Gauge / MetricGrid ------------------------------------------------------------------

    [Fact]
    public void Gauge_WideCharacterLabel_RendersTheWholeLabel()
    {
        var buffer = new CellBuffer(10, 1);

        new Gauge(0.5, Style.Default, Style.Default, "日本語").Render(new Rect(0, 0, 10, 1), buffer);

        var row = Row(buffer);
        Assert.Contains("日", row, StringComparison.Ordinal);
        Assert.Contains("語", row, StringComparison.Ordinal);
    }

    [Fact]
    public void MetricGrid_CjkValueWithFraction_DoesNotThrow()
    {
        var buffer = new CellBuffer(40, 1);
        var metrics = new List<MetricItem> { new("Load", "日本語", MetricState.Good, 0.5) };

        new MetricGrid(metrics, Theme.Dark).Render(new Rect(0, 0, 40, 1), buffer);

        Assert.Contains("日", Row(buffer), StringComparison.Ordinal);
    }

    // ---- Modals ------------------------------------------------------------------------------

    [Fact]
    public void ModalHelper_Fill_WithNegativeWidth_DoesNotThrow()
    {
        var buffer = new CellBuffer(5, 2);

        ModalHelper.Fill(new Rect(0, 0, -2, 1), Style.Default, buffer);

        Assert.Equal("     ", Row(buffer, 0));
    }

    [Fact]
    public void ConfirmModal_ContainerNarrowerThanTheModal_DoesNotThrow()
    {
        var buffer = new CellBuffer(3, 10);

        ConfirmModal.Draw(
            new Rect(0, 0, 3, 10), buffer, "Title", "Message", "Sub", "Yes", "No",
            Style.Default, Style.Default, Style.Default, Style.Default, Style.Default,
            out var yesRect, out var noRect);

        Assert.True(yesRect.Width >= 0 && noRect.Width >= 0);
    }

    // ---- CodeBlock ---------------------------------------------------------------------------

    [Fact]
    public void CodeBlock_UnterminatedStringOfBackslashes_RendersQuickly()
    {
        // The old pattern backtracked exponentially on this input: 40 backslashes took seconds.
        var code = "\"" + new string('\\', 3000);
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();

        new CodeBlock(code).Render(new Rect(0, 0, 80, 2), new CellBuffer(80, 2));

        stopwatch.Stop();
        Assert.True(stopwatch.ElapsedMilliseconds < 5000, $"took {stopwatch.ElapsedMilliseconds} ms");
    }

    // ---- DiffBlock ---------------------------------------------------------------------------

    [Fact]
    public void DiffBlock_RemovedLineStartingWithDashes_IsContentNotAHeader()
    {
        var parsed = DiffBlock.ParseUnified("@@ -1,2 +1,1 @@\n----\n keep\n-x\n");

        Assert.Equal(DiffLineKind.Hunk, parsed[0].Kind);
        Assert.Equal(DiffLineKind.Removed, parsed[1].Kind);
        Assert.Equal(1, parsed[1].OldLine);
        Assert.Equal(DiffLineKind.Context, parsed[2].Kind);
        Assert.Equal(2, parsed[2].OldLine);
        Assert.Equal(1, parsed[2].NewLine);
        Assert.Equal(DiffLineKind.Removed, parsed[3].Kind);
        Assert.Equal(3, parsed[3].OldLine);
    }

    [Fact]
    public void DiffBlock_FileHeadersBeforeAHunk_AreStillHeaders()
    {
        var parsed = DiffBlock.ParseUnified("--- a/f\n+++ b/f\n@@ -1 +1 @@\n-old\n+new\n");

        Assert.Equal(DiffLineKind.Header, parsed[0].Kind);
        Assert.Equal(DiffLineKind.Header, parsed[1].Kind);
        Assert.Equal(DiffLineKind.Hunk, parsed[2].Kind);
        Assert.Equal(DiffLineKind.Removed, parsed[3].Kind);
        Assert.Equal(DiffLineKind.Added, parsed[4].Kind);
    }

    // ---- Table -------------------------------------------------------------------------------

    [Fact]
    public void Table_BorderedThreeColumns_RightBorderIsAtTheEdge()
    {
        var columns = new List<TableColumn>
        {
            new("A", ColumnWidth.Star()), new("B", ColumnWidth.Star()), new("C", ColumnWidth.Star()),
        };
        var rows = new List<IReadOnlyList<Span>>
        {
            new List<Span> { new("x", Style.Default), new("y", Style.Default), new("z", Style.Default) },
        };
        var buffer = new CellBuffer(30, 3);

        new Table(columns, rows, Style.Default, bordered: true).Render(new Rect(0, 0, 30, 3), buffer);

        Assert.Equal(new Rune('╮'), buffer[29, 0].Rune);
    }

    // ---- CommandMenu -------------------------------------------------------------------------

    [Fact]
    public void CommandMenu_ItemWithDetail_DetailIsNotOverwrittenByTheNextItem()
    {
        var items = new List<CommandMenuItem>
        {
            new("G", "First", 'a', Detail: "detail one"),
            new("G", "Second", 'b', Detail: "detail two"),
        };
        var buffer = new CellBuffer(30, 6);

        new CommandMenu(items, 0, Theme.Dark).Render(new Rect(0, 0, 30, 6), buffer);

        Assert.Contains("detail one", Row(buffer, 2), StringComparison.Ordinal);
        Assert.Contains("Second", Row(buffer, 3), StringComparison.Ordinal);
        Assert.DoesNotContain("one", Row(buffer, 3), StringComparison.Ordinal);
        Assert.Contains("detail two", Row(buffer, 4), StringComparison.Ordinal);
    }

    [Fact]
    public void CommandMenu_ClickOnDetailLine_SelectsItsItem()
    {
        var items = new List<CommandMenuItem>
        {
            new("G", "First", 'a', Detail: "detail one"),
            new("G", "Second", 'b', Detail: "detail two"),
        };
        var area = new Rect(0, 0, 30, 6);

        Assert.Equal(0, CommandMenu.HitTest(area, items, 5, 2));
        Assert.Equal(1, CommandMenu.HitTest(area, items, 5, 3));
        Assert.Equal(1, CommandMenu.HitTest(area, items, 5, 4));
    }

    // ---- Layout ------------------------------------------------------------------------------

    [Fact]
    public void Layout_FixedSizeLargerThanTheArea_StaysInsideIt()
    {
        var parts = Layout.Vertical()
            .Constraints(new Constraint.Length(30), new Constraint.Fill())
            .Split(new Rect(0, 0, 10, 20));

        Assert.Equal(20, parts[0].Height);
        Assert.Equal(0, parts[1].Height);
        Assert.True(parts[0].Bottom <= 20);
    }

    // ---- LogViewport -------------------------------------------------------------------------

    [Fact]
    public void LogViewport_CultureHighlightWithIgnorableCharacter_DoesNotThrow()
    {
        var buffer = new CellBuffer(10, 1);
        var highlights = new List<LogHighlightRule>
        {
            new("ab​", Style.Default, StringComparison.CurrentCulture),
        };

        new LogViewport(new List<string> { "ab" }, new ViewportState(0), Style.Default, highlights, showScrollbar: false)
            .Render(new Rect(0, 0, 10, 1), buffer);

        Assert.StartsWith("ab", Row(buffer), StringComparison.Ordinal);
    }

    // ---- NumberInput -------------------------------------------------------------------------

    [Fact]
    public void NumberInput_UpAtMaximum_StaysAtMaximum()
    {
        var state = new NumberInputState(int.MaxValue).HandleKey(Key(ConsoleKey.UpArrow));

        Assert.Equal(int.MaxValue, state.Value);
    }

    [Fact]
    public void NumberInput_DownAtMinimum_StaysAtMinimum()
    {
        var state = new NumberInputState(int.MinValue).HandleKey(Key(ConsoleKey.DownArrow));

        Assert.Equal(int.MinValue, state.Value);
    }

    [Fact]
    public void NumberInput_NonAsciiDigit_IsIgnored()
    {
        var state = new NumberInputState(0).HandleKey(Key(ConsoleKey.NoName, '٣'));

        Assert.Equal(0, state.Value);
    }

    // ---- ActionRequiredPanel -----------------------------------------------------------------

    [Fact]
    public void ActionRequiredPanel_SelectionBeyondTheVisibleRows_StaysVisible()
    {
        var actions = new List<ActionChoice>
        {
            new("One"), new("Two"), new("Three"), new("Four"), new("Five"),
        };
        var area = new Rect(0, 0, 40, 6);
        var buffer = new CellBuffer(40, 6);

        new ActionRequiredPanel("Title", "Summary", actions, new ActionRequiredState(4), Theme.Dark)
            .Render(area, buffer);

        var rendered = string.Join("|", Enumerable.Range(0, 6).Select(y => Row(buffer, y)));
        Assert.Contains("Five", rendered, StringComparison.Ordinal);
    }

    [Fact]
    public void ActionRequiredPanel_ClickOnTheLastRow_SelectsTheVisibleAction()
    {
        var area = new Rect(0, 0, 40, 6);

        // Rows show actions 2..4 here, so the bottom row (y = 4) is action 4.
        Assert.Equal(4, ActionRequiredPanel.HitTest(area, 5, 4, 1, 4));
    }

    // ---- AddressBar --------------------------------------------------------------------------

    [Fact]
    public void AddressBar_NarrowBar_DoesNotDrawPastItsWidth()
    {
        var buffer = new CellBuffer(40, 1);
        var bar = new AddressBar(
            "OpenTail", new TextInputState("/a/b", 0), focused: false, cursorBlinkFrame: 0,
            buttonGlyph: "⚙", Style.Default, Style.Default, Style.Default, Style.Default,
            Style.Default, Style.Default, Style.Default, Style.Default, Style.Default);

        bar.Render(new Rect(0, 0, 12, 1), buffer);

        for (var x = 12; x < 40; x++)
            Assert.Equal(new Rune(' '), buffer[x, 0].Rune);
    }
}
