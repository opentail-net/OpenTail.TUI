namespace OpenTail.TUI.Tests;

public class TextAreaStateTests
{
    private static KeyMsg Key(ConsoleKey key, char ch = '\0') => new(key, ch, false, false, false);

    [Fact]
    public void HandleKey_Enter_InsertsNewlineAndAdvancesCursorPastIt()
    {
        var state = new TextAreaState("ab", 1).HandleKey(Key(ConsoleKey.Enter));

        Assert.Equal("a\nb", state.Value);
        Assert.Equal(2, state.Cursor);
    }

    [Fact]
    public void HandleKey_TypingChar_InsertsAtCursor()
    {
        var state = new TextAreaState("ac", 1).HandleKey(Key(ConsoleKey.B, 'b'));

        Assert.Equal("abc", state.Value);
        Assert.Equal(2, state.Cursor);
    }

    [Fact]
    public void HandleKey_DownArrow_MovesToSameColumnOnNextLine()
    {
        var state = new TextAreaState("abc\nde", 1); // cursor after 'a' on line 0

        state = state.HandleKey(Key(ConsoleKey.DownArrow));

        // Line 1 ("de") is shorter than column 1 would be on line 0 — column 1 still exists ('e').
        Assert.Equal(5, state.Cursor); // index of 'e' on the second line
    }

    [Fact]
    public void HandleKey_DownArrow_ClampsColumnToShorterTargetLine()
    {
        var state = new TextAreaState("abcdef\nxy", 4); // cursor at column 4 on line 0

        state = state.HandleKey(Key(ConsoleKey.DownArrow));

        // Line 1 ("xy") only has 2 columns — cursor clamps to end of that line, not column 4.
        Assert.Equal("abcdef\nxy".Length, state.Cursor);
    }

    [Fact]
    public void HandleKey_UpArrow_OnFirstLine_DoesNotMove()
    {
        var state = new TextAreaState("abc", 1).HandleKey(Key(ConsoleKey.UpArrow));

        Assert.Equal(1, state.Cursor);
    }

    [Fact]
    public void HandleKey_DownArrow_OnLastLine_DoesNotMove()
    {
        var state = new TextAreaState("abc", 1).HandleKey(Key(ConsoleKey.DownArrow));

        Assert.Equal(1, state.Cursor);
    }

    [Fact]
    public void HandleKey_UpThenDown_ReturnsToOriginalColumn()
    {
        var original = new TextAreaState("abcdef\nxyz", 9); // column 2 on the second line ("xyz")

        var roundTripped = original.HandleKey(Key(ConsoleKey.UpArrow)).HandleKey(Key(ConsoleKey.DownArrow));

        Assert.Equal(original.Cursor, roundTripped.Cursor);
    }

    [Fact]
    public void HandleKey_Home_JumpsToStartOfCurrentLine_NotStartOfString()
    {
        var state = new TextAreaState("abc\ndef", 6); // cursor after 'e' on the second line

        state = state.HandleKey(Key(ConsoleKey.Home));

        Assert.Equal(4, state.Cursor); // start of "def", not 0
    }

    [Fact]
    public void HandleKey_End_JumpsToEndOfCurrentLine_NotEndOfString()
    {
        var state = new TextAreaState("abc\ndef", 4); // cursor at start of second line

        state = state.HandleKey(Key(ConsoleKey.End));

        Assert.Equal(7, state.Cursor); // end of "def", i.e. end of string here
    }

    [Fact]
    public void HandleKey_EndOnFirstLine_StopsBeforeTheNewline()
    {
        var state = new TextAreaState("abc\ndef", 0);

        state = state.HandleKey(Key(ConsoleKey.End));

        Assert.Equal(3, state.Cursor); // right before '\n', not into the second line
    }

    [Fact]
    public void HandleKey_Backspace_AcrossLineBoundary_JoinsLines()
    {
        var state = new TextAreaState("abc\ndef", 4); // cursor right after the newline

        state = state.HandleKey(Key(ConsoleKey.Backspace, '\b'));

        Assert.Equal("abcdef", state.Value);
        Assert.Equal(3, state.Cursor);
    }

    [Fact]
    public void HandleKey_Backspace_RemovesWholeSurrogatePair()
    {
        var state = new TextAreaState("a😀b", 3);

        state = state.HandleKey(Key(ConsoleKey.Backspace, '\b'));

        Assert.Equal("ab", state.Value);
        Assert.Equal(1, state.Cursor);
    }

    [Fact]
    public void HandleKey_LeftRightArrows_MoveByGraphemeNotUtf16Code()
    {
        var state = new TextAreaState("a😀b", 1);

        state = state.HandleKey(Key(ConsoleKey.RightArrow));
        Assert.Equal(3, state.Cursor); // past the whole surrogate pair, not into the middle of it

        state = state.HandleKey(Key(ConsoleKey.LeftArrow));
        Assert.Equal(1, state.Cursor);
    }

    [Fact]
    public void HandleKey_ControlCharacterOtherThanHandledKeys_IsIgnored()
    {
        var state = new TextAreaState("ab", 1).HandleKey(new KeyMsg(ConsoleKey.Tab, '\t', false, false, false));

        Assert.Equal("ab", state.Value);
    }

    [Fact]
    public void Render_ScrollsVerticallyToKeepCursorLineVisible()
    {
        var lines = string.Join('\n', Enumerable.Range(0, 20).Select(i => $"line{i}"));
        var cursorAtLine15 = lines.Split('\n').Take(15).Sum(l => l.Length + 1); // start of "line15"
        var state = new TextAreaState(lines, cursorAtLine15);
        var buffer = new CellBuffer(10, 5);

        new TextArea(state, Style.Default, Style.Default.WithReverse()).Render(new Rect(0, 0, 10, 5), buffer);

        var rendered = string.Join('\n', Enumerable.Range(0, 5).Select(y =>
        {
            var sb = new StringBuilder();
            for (var x = 0; x < 10; x++) sb.Append(buffer[x, y].Rune.ToString());
            return sb.ToString();
        }));

        Assert.Contains("line15", rendered, StringComparison.Ordinal);
    }

    [Fact]
    public void Render_NegativeAreaY_DoesNotThrow()
    {
        // Regression test: the cursor-highlight branch reads the buffer through the raw indexer
        // (no bounds checking, unlike SetCell), so a negative area.Y — which a multi-line area can
        // easily produce via cursorRow = area.Y + (cursorLine - start) — must be rejected explicitly
        // rather than relying on `cursorRow < buffer.Height` alone (a negative row also satisfies that).
        var buffer = new CellBuffer(10, 5);
        var state = new TextAreaState("hello", 5);

        var exception = Record.Exception(() =>
            new TextArea(state, Style.Default, Style.Default).Render(new Rect(0, -1, 10, 1), buffer));

        Assert.Null(exception);
    }

    [Fact]
    public void Render_ScrollCutInsideAWideGlyph_PutsTheCursorAfterTheLastCharacter()
    {
        // "世世世a" is seven columns with the cursor at the end, and a five-column area scrolls by three. The cut falls inside
        // the second 世, so the first two glyphs go: four columns are skipped, not three. The line then starts with "世a", and
        // the cursor is after the "a", at column 3. It used to be drawn at column 4, one past the text.
        var buffer = new CellBuffer(5, 1);
        var cursorStyle = Style.Default.WithBackground(Color.Black);

        new TextArea(new TextAreaState("世世世a", 4), Style.Default, cursorStyle).Render(new Rect(0, 0, 5, 1), buffer);

        Assert.Equal(new Rune('a'), buffer[2, 0].Rune);
        Assert.Equal(cursorStyle, buffer[3, 0].Style);
        Assert.NotEqual(cursorStyle, buffer[4, 0].Style);
    }
}
