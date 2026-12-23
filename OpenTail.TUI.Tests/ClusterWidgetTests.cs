namespace OpenTail.TUI.Tests;

// Gauge, Marquee, RainbowText and TextArea draw and scroll by grapheme cluster, the same unit as CellBuffer.SetText.
// Each case here is one the old per-code-point code drew wrongly: a ZWJ family split into three emoji, a combining
// mark dropped from a label, and a scroll that started in the middle of a joined emoji.
public class ClusterWidgetTests
{
    private const string Family = "👨‍👩‍👧"; // three emoji joined by zero-width joiners: one glyph, two columns

    private static readonly Rune Block = new('█');

    [Fact]
    public void Gauge_LabelWithJoinedEmoji_IsOneTwoColumnGlyph()
    {
        var buffer = new CellBuffer(10, 1);

        new Gauge(0.0, Style.Default, Style.Default, label: Family).Render(new Rect(0, 0, 10, 1), buffer);

        // The label is two columns, centred in ten: columns 4 and 5.
        Assert.Equal(new Rune(0x1F468), buffer[4, 0].Rune);
        Assert.Contains("‍", buffer[4, 0].Marks, StringComparison.Ordinal);
        Assert.Equal(TextWidth.WideContinuation, buffer[5, 0].Rune);
        Assert.Equal(Block, buffer[3, 0].Rune);
        Assert.Equal(Block, buffer[6, 0].Rune);
    }

    [Fact]
    public void Gauge_LabelWithCombiningMark_KeepsTheMark()
    {
        var buffer = new CellBuffer(10, 1);

        new Gauge(0.0, Style.Default, Style.Default, label: "é").Render(new Rect(0, 0, 10, 1), buffer);

        Assert.Equal(new Rune('e'), buffer[4, 0].Rune);
        Assert.Equal("́", buffer[4, 0].Marks);
    }

    [Fact]
    public void Marquee_JoinedEmoji_ScrollsAsOneGlyph()
    {
        var buffer = new CellBuffer(6, 1);

        new Marquee(Family + "abcdefghij", phase: 0).Render(new Rect(0, 0, 6, 1), buffer);

        Assert.Equal(new Rune(0x1F468), buffer[0, 0].Rune);
        Assert.Contains("‍", buffer[0, 0].Marks, StringComparison.Ordinal);
        Assert.Equal(TextWidth.WideContinuation, buffer[1, 0].Rune);
        Assert.Equal(new Rune('a'), buffer[2, 0].Rune);
        Assert.Equal(new Rune('d'), buffer[5, 0].Rune);
    }

    [Fact]
    public void RainbowText_JoinedEmoji_IsOneColouredGlyph()
    {
        var buffer = new CellBuffer(5, 1);

        new RainbowText(Family + "x", phase: 0).Render(new Rect(0, 0, 5, 1), buffer);

        Assert.Equal(new Rune(0x1F468), buffer[0, 0].Rune);
        Assert.Contains("‍", buffer[0, 0].Marks, StringComparison.Ordinal);
        Assert.Equal(TextWidth.WideContinuation, buffer[1, 0].Rune);
        Assert.Equal(new Rune('x'), buffer[2, 0].Rune);
    }

    [Fact]
    public void TextArea_ScrollCutLandingInsideAJoinedEmoji_StartsAtTheNextCluster()
    {
        // The family is two columns. The cursor is after "b", so the line is three columns wide and the
        // three-column area scrolls by one: the family is dropped whole, and "b" is what remains.
        var buffer = new CellBuffer(5, 1);
        var state = new TextAreaState(Family + "b", Family.Length + 1);

        new TextArea(state, Style.Default, Style.Default).Render(new Rect(0, 0, 3, 1), buffer);

        Assert.Equal(new Rune('b'), buffer[0, 0].Rune);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TextCursorPreservesWideEmojiCluster(bool multiline)
    {
        var buffer = new CellBuffer(6, 1);
        var cursorStyle = Style.Default.WithReverse();
        IWidget widget = multiline
            ? new TextArea(new TextAreaState("❤️x", 0), Style.Default, cursorStyle)
            : new TextInput(new TextInputState("❤️x", 0), Style.Default, cursorStyle);
        widget.Render(new Rect(0, 0, 6, 1), buffer);

        Assert.Equal("️", buffer[0, 0].Marks);
        Assert.Equal(TextWidth.WideContinuation, buffer[1, 0].Rune);
        Assert.Equal(cursorStyle, buffer[0, 0].Style);
        Assert.Equal(cursorStyle, buffer[1, 0].Style);
    }

    [Fact]
    public void MoveCursorTo_ClearsTheRememberedColumn_SoTheNextDownStartsFromTheClick()
    {
        // Up remembers column 5. A click then puts the cursor at column 0 of line 1, and Down must use column 0 (index 14),
        // not the remembered 5, which would land at the end of the two-character line.
        var state = new TextAreaState("abcdef\nabcdef\nab", 12);
        var up = state.HandleKey(new KeyMsg(ConsoleKey.UpArrow, '\0', false, false, false));
        Assert.Equal(5, up.PreferredColumn);

        var clicked = up.MoveCursorTo(7);
        Assert.Null(clicked.PreferredColumn);

        var down = clicked.HandleKey(new KeyMsg(ConsoleKey.DownArrow, '\0', false, false, false));
        Assert.Equal(14, down.Cursor);
    }
}
