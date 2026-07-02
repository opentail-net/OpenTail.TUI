namespace OpenTail.TUI.Tests;

public class RenderToStringTests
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
    public void Text_RendersContentAtGivenPosition()
    {
        var buffer = new CellBuffer(10, 1);
        new Text("hello", Style.Default).Render(new Rect(2, 0, 8, 1), buffer);

        var rows = ToRows(buffer);
        Assert.Equal("  hello   ", rows[0]);
    }

    [Fact]
    public void Box_DrawsBorderAndTitle()
    {
        var buffer = new CellBuffer(10, 3);
        new Box("hi").Render(new Rect(0, 0, 10, 3), buffer);

        var rows = ToRows(buffer);
        Assert.StartsWith("┌", rows[0]);
        Assert.EndsWith("┐", rows[0]);
        Assert.StartsWith("│", rows[1]);
        Assert.EndsWith("│", rows[1]);
        Assert.StartsWith("└", rows[2]);
        Assert.EndsWith("┘", rows[2]);
    }

    [Fact]
    public void ListView_HighlightsSelectedItem()
    {
        var buffer = new CellBuffer(10, 3);
        var selectedStyle = Style.Default.WithBold();
        new ListView(["one", "two", "three"], 1, Style.Default, selectedStyle).Render(new Rect(0, 0, 10, 3), buffer);

        Assert.Equal(selectedStyle, buffer[0, 1].Style);
        Assert.NotEqual(selectedStyle, buffer[0, 0].Style);
    }

    [Fact]
    public void TextInputState_HandlesTypingAndBackspace()
    {
        var state = TextInputState.Empty;
        state = state.HandleKey(new KeyMsg(ConsoleKey.A, 'a', false, false, false));
        state = state.HandleKey(new KeyMsg(ConsoleKey.B, 'b', false, false, false));
        Assert.Equal("ab", state.Value);
        Assert.Equal(2, state.Cursor);

        state = state.HandleKey(new KeyMsg(ConsoleKey.Backspace, '\b', false, false, false));
        Assert.Equal("a", state.Value);
        Assert.Equal(1, state.Cursor);
    }

    [Fact]
    public void TextInput_ScrollsToKeepCursorVisibleForLongValue()
    {
        var buffer = new CellBuffer(5, 1);
        var state = new TextInputState("abcdefghij", 8);
        new TextInput(state, Style.Default, Style.Default.WithReverse()).Render(new Rect(0, 0, 5, 1), buffer);

        var rows = ToRows(buffer);
        Assert.Equal("efghi", rows[0]);
        Assert.Equal(Style.Default.WithReverse(), buffer[4, 0].Style);
    }

    [Fact]
    public void TextInput_HitTest_MapsClickThroughScrollOffset()
    {
        var area = new Rect(0, 0, 5, 1);
        var state = new TextInputState("abcdefghij", 8);

        Assert.Equal(4, TextInput.HitTest(area, state, clickX: 0));
        Assert.Equal(8, TextInput.HitTest(area, state, clickX: 4));
    }

    [Fact]
    public void Viewport_ShowsSliceStartingAtScrollOffset()
    {
        var buffer = new CellBuffer(10, 2);
        var lines = new[] { "line0", "line1", "line2", "line3" };
        new Viewport(lines, new ViewportState(1), Style.Default, showScrollbar: false)
            .Render(new Rect(0, 0, 10, 2), buffer);

        var rows = ToRows(buffer);
        Assert.StartsWith("line1", rows[0]);
        Assert.StartsWith("line2", rows[1]);
    }

    [Fact]
    public void ViewportState_EndKeyScrollsToBottom()
    {
        var state = ViewportState.Top.HandleKey(
            new KeyMsg(ConsoleKey.End, '\0', false, false, false), contentHeight: 10, visibleHeight: 4);

        Assert.Equal(6, state.Offset);
    }

    [Fact]
    public void Viewport_DrawsScrollbarOnlyWhenContentOverflows()
    {
        var overflowing = new CellBuffer(10, 4);
        var manyLines = Enumerable.Range(0, 20).Select(i => $"line{i}").ToArray();
        new Viewport(manyLines, ViewportState.Top, Style.Default).Render(new Rect(0, 0, 10, 4), overflowing);
        var trackChar = overflowing[9, 0].Rune;
        Assert.True(trackChar == new Rune('█') || trackChar == new Rune('│'));

        var fitting = new CellBuffer(10, 4);
        new Viewport(["a", "b"], ViewportState.Top, Style.Default).Render(new Rect(0, 0, 10, 4), fitting);
        Assert.Equal(new Rune(' '), fitting[9, 0].Rune);
    }

    [Fact]
    public void Table_TwoStarColumns_SplitEvenlyAndFillWidth()
    {
        var columns = new[]
        {
            new TableColumn("Left", ColumnWidth.Star()),
            new TableColumn("Right", ColumnWidth.Star()),
        };
        var buffer = new CellBuffer(21, 1);
        new Table(columns, Array.Empty<IReadOnlyList<string>>(), Style.Default, Style.Default)
            .Render(new Rect(0, 0, 21, 1), buffer);

        var row = ToRows(buffer)[0];
        Assert.Equal("Left", row[..4]);
        Assert.Equal("Right", row.Substring(11, 5));
    }

    [Fact]
    public void ListView_HitTest_ReturnsClickedIndex_OrNullOutsideItems()
    {
        var area = new Rect(0, 0, 10, 5);

        Assert.Equal(2, ListView.HitTest(area, itemCount: 4, selectedIndex: 0, clickY: 2));
        Assert.Null(ListView.HitTest(area, itemCount: 4, selectedIndex: 0, clickY: 4));
    }

    [Fact]
    public void Table_StarColumnsResolveProportionallyToAvailableWidth()
    {
        var columns = new[]
        {
            new TableColumn("Name", ColumnWidth.Star(2)),
            new TableColumn("Status", ColumnWidth.Fixed(6)),
            new TableColumn("Notes", ColumnWidth.Star(1)),
        };
        var rows = Array.Empty<IReadOnlyList<string>>();

        var narrow = new CellBuffer(30, 1);
        new Table(columns, rows, Style.Default, Style.Default).Render(new Rect(0, 0, 30, 1), narrow);
        var narrowRow = ToRows(narrow)[0];

        var wide = new CellBuffer(60, 1);
        new Table(columns, rows, Style.Default, Style.Default).Render(new Rect(0, 0, 60, 1), wide);
        var wideRow = ToRows(wide)[0];

        Assert.Equal(15, narrowRow.IndexOf("Status", StringComparison.Ordinal));
        Assert.Equal(35, wideRow.IndexOf("Status", StringComparison.Ordinal));
    }
}
