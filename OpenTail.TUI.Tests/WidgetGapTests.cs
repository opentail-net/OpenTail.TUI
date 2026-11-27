namespace OpenTail.TUI.Tests;

// Regression tests for three widget gaps: Tabs had no hit-test, Paragraph cut long words that have
// no spaces (CJK text), and CheckboxList threw on a default (null-items) state.
public class WidgetGapTests
{
    private static string Row(CellBuffer buffer, int y = 0)
    {
        var sb = new StringBuilder();
        for (var x = 0; x < buffer.Width; x++)
            sb.Append(buffer[x, y].Rune.ToString());
        return sb.ToString();
    }

    // ---- Tabs --------------------------------------------------------------------------------

    private static readonly IReadOnlyList<string> Titles = new List<string> { "One", "Two", "Three" };

    [Fact]
    public void Tabs_HitTest_ReturnsTheTabUnderTheClick()
    {
        // Layout on a 30-column row: "One" 0-2, divider 3-5, "Two" 6-8, divider 9-11, "Three" 12-16.
        var area = new Rect(0, 0, 30, 1);

        Assert.Equal(0, Tabs.HitTest(area, Titles, clickX: 1, clickY: 0));
        Assert.Equal(1, Tabs.HitTest(area, Titles, clickX: 7, clickY: 0));
        Assert.Equal(2, Tabs.HitTest(area, Titles, clickX: 13, clickY: 0));
    }

    [Fact]
    public void Tabs_HitTest_ReturnsNullOnDividersEmptySpaceAndOtherRows()
    {
        var area = new Rect(0, 0, 30, 1);

        Assert.Null(Tabs.HitTest(area, Titles, clickX: 4, clickY: 0));   // divider
        Assert.Null(Tabs.HitTest(area, Titles, clickX: 25, clickY: 0));  // past the last tab
        Assert.Null(Tabs.HitTest(area, Titles, clickX: 1, clickY: 1));   // another row
    }

    [Fact]
    public void Tabs_HitTest_AgreesWithWhatIsRendered()
    {
        var buffer = new CellBuffer(30, 1);
        new Tabs(Titles, activeIndex: 2).Render(new Rect(0, 0, 30, 1), buffer);

        // Whatever letter is drawn at a column belongs to the tab that HitTest reports for it.
        Assert.Equal('T', buffer[12, 0].Rune.Value);
        Assert.Equal(2, Tabs.HitTest(new Rect(0, 0, 30, 1), Titles, clickX: 12, clickY: 0));
    }

    // ---- Paragraph ---------------------------------------------------------------------------

    private static string TextOf(CellBuffer buffer)
    {
        var sb = new StringBuilder();
        for (var y = 0; y < buffer.Height; y++)
        {
            var row = new StringBuilder();
            for (var x = 0; x < buffer.Width; x++)
            {
                var rune = buffer[x, y].Rune;
                if (rune == TextWidth.WideContinuation)
                    continue;
                row.Append(rune.ToString());
            }

            sb.Append(row.ToString().TrimEnd());
        }

        return sb.ToString();
    }

    [Fact]
    public void Paragraph_LongCjkTextWithoutSpaces_WrapsInsteadOfBeingCut()
    {
        // "日本語テキスト" is 14 columns and has no spaces. In 6 columns it should wrap onto three rows.
        var buffer = new CellBuffer(6, 5);

        new Paragraph("日本語テキスト").Render(new Rect(0, 0, 6, 5), buffer);

        Assert.Equal("日本語テキスト", TextOf(buffer));
    }

    [Fact]
    public void Paragraph_LongAsciiWordWithoutSpaces_WrapsInsteadOfBeingCut()
    {
        var buffer = new CellBuffer(5, 4);

        new Paragraph("abcdefghij").Render(new Rect(0, 0, 5, 4), buffer);

        Assert.Equal("abcdefghij", TextOf(buffer));
    }

    [Fact]
    public void Paragraph_EllipsisOverflow_StillTruncatesALongWord()
    {
        var buffer = new CellBuffer(6, 2);

        new Paragraph("日本語テキスト", overflow: TextOverflow.Ellipsis).Render(new Rect(0, 0, 6, 2), buffer);

        Assert.Contains('…', Row(buffer, 0));
    }

    // ---- CheckboxList ------------------------------------------------------------------------

    [Fact]
    public void CheckboxList_DefaultState_KeyDoesNotThrowAndChangesNothing()
    {
        var state = default(CheckboxListState);

        var next = state.HandleKey(new KeyMsg(ConsoleKey.DownArrow, '\0', false, false, false));
        var toggled = state.HandleKey(new KeyMsg(ConsoleKey.Spacebar, ' ', false, false, false));

        Assert.Equal(0, next.SelectedIndex);
        Assert.Null(toggled.Items);
    }

    [Fact]
    public void CheckboxList_DefaultState_MouseDoesNotThrow()
    {
        var state = default(CheckboxListState);

        var next = state.HandleMouse(new MouseMsg(1, 1, MouseButton.Left, 20, 10), new Rect(0, 0, 20, 5));

        Assert.Null(next.Items);
    }
}
