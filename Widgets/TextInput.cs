namespace OpenTail.TUI.Widgets;

/// <summary>Pure editing-state transitions for a single-line text field — the same key-handling
/// logic FlightDeck's <c>FlightDeckInput.ReadTextOrBack</c> hand-rolls today, extracted so it's
/// reusable and unit-testable on its own. The state can hold a selection: Shift with a movement key extends it, Ctrl+A
/// selects everything, and typed or pasted text replaces it.</summary>
public record struct TextInputState
{
    private string? _value;

    // The parameter names match the old positional record, so callers can still write Cursor: and Value:.
    public TextInputState(string Value, int Cursor)
    {
        _value = Value;
        this.Cursor = Cursor;
    }

    /// <summary>The text. Null-safe: default(TextInputState) reads as empty instead of throwing.</summary>
    public string Value
    {
        get => _value ?? string.Empty;
        init => _value = value;
    }

    public int Cursor { get; init; }

    /// <summary>The other end of the selection. The selection runs from it to the cursor. Null when nothing is selected.</summary>
    public int? Anchor { get; init; }

    public static readonly TextInputState Empty = new(string.Empty, 0);

    /// <summary>The selected range, in string indexes. Empty when nothing is selected.</summary>
    internal (int Start, int End) SelectionRange
    {
        get
        {
            var cursor = ClampToTextElementBoundary(Value, Cursor);
            var anchor = Anchor is { } a ? ClampToTextElementBoundary(Value, a) : cursor;
            return (Math.Min(anchor, cursor), Math.Max(anchor, cursor));
        }
    }

    /// <summary>True when some text is selected.</summary>
    public bool HasSelection => SelectionRange is var (start, end) && start != end;

    /// <summary>The selected text, or an empty string when nothing is selected.</summary>
    public string SelectedText
    {
        get
        {
            var (start, end) = SelectionRange;
            return start == end ? string.Empty : Value[start..end];
        }
    }

    /// <summary>Selects the whole value, with the cursor at its end.</summary>
    public TextInputState SelectAll() => new(Value, Value.Length) { Anchor = 0 };

    /// <summary>Removes the selected text, and the cursor goes to where the selection began. Unchanged when nothing is selected.</summary>
    public TextInputState DeleteSelection()
    {
        var (start, end) = SelectionRange;
        return start == end ? this : new TextInputState(Value.Remove(start, end - start), start);
    }

    public TextInputState HandleKey(KeyMsg key)
    {
        // Ctrl+A selects everything. Shift with a movement key extends the selection, and a movement without Shift ends it.
        if (key.Control && key.Key == ConsoleKey.A)
            return SelectAll();

        var cursor = ClampToTextElementBoundary(Value, Cursor);

        switch (key.Key)
        {
            case ConsoleKey.LeftArrow:
                if (!key.Shift && HasSelection)
                    return Collapse(SelectionRange.Start);

                return MoveTo(key.Shift, PreviousTextElementBoundary(Value, cursor));

            case ConsoleKey.RightArrow:
                if (!key.Shift && HasSelection)
                    return Collapse(SelectionRange.End);

                return MoveTo(key.Shift, NextTextElementBoundary(Value, cursor));

            case ConsoleKey.Home:
                return MoveTo(key.Shift, 0);

            case ConsoleKey.End:
                return MoveTo(key.Shift, Value.Length);

            case ConsoleKey.Backspace:
                if (HasSelection)
                    return DeleteSelection();

                if (cursor == 0)
                    return this;

                var previous = PreviousTextElementBoundary(Value, cursor);
                return previous == cursor
                    ? this
                    : new TextInputState(Value.Remove(previous, cursor - previous), previous);

            case ConsoleKey.Delete:
                if (HasSelection)
                    return DeleteSelection();

                if (cursor >= Value.Length)
                    return this;

                var next = NextTextElementBoundary(Value, cursor);
                return next == cursor
                    ? this
                    : new TextInputState(Value.Remove(cursor, next - cursor), cursor);

            default:
                if (IsAltShortcut(key) || char.IsControl(key.Char))
                    return this;

                // Typed text replaces the selection, if there is one.
                return (HasSelection ? DeleteSelection() : this).InsertAtCursor(key.Char.ToString());
        }
    }

    /// <summary>Inserts pasted or typed text, replacing the selection if there is one, and leaves the cursor after it. A single-line
    /// field has no line to put a line break on, so line breaks become spaces. Other control characters and directional overrides are
    /// dropped.</summary>
    public TextInputState Insert(string text)
    {
        // Sanitise first: text with nothing usable in it must not delete the selection.
        var cleaned = ToSingleLine(text ?? string.Empty);
        if (cleaned.Length == 0)
            return this;

        var basis = HasSelection ? DeleteSelection() : this;
        return basis.InsertAtCursor(cleaned);
    }

    /// <summary>Alt with a character is a shortcut, not text. Control with Alt is left alone: Windows reports AltGr as
    /// Control plus Alt, and AltGr types characters on many keyboard layouts.</summary>
    internal static bool IsAltShortcut(KeyMsg key) => key.Alt && !key.Control;

    /// <summary>Copy-on-select, an option that is off unless <paramref name="enabled"/> is true. After a key has changed the selected
    /// text to something non-empty, this returns a command that copies it through <paramref name="clipboard"/>. Otherwise it returns
    /// null: typing, collapsing a selection, or a selection whose text did not change copies nothing.</summary>
    public static Cmd? CopyOnSelect(bool enabled, TextInputState before, TextInputState after, IClipboard clipboard)
    {
        if (!enabled || !after.HasSelection)
            return null;

        var selected = after.SelectedText;
        return selected == before.SelectedText ? null : Cmds.SetClipboard(clipboard, selected);
    }

    internal static string ToSingleLine(string text)
    {
        var sb = new StringBuilder(text.Length);
        foreach (var rune in text.Replace("\r\n", "\n").EnumerateRunes())
        {
            if (rune.Value is 0x0A or 0x0D or 0x09)
                sb.Append(' ');
            else if (!Rune.IsControl(rune) && !TextWidth.IsDirectionalControl(rune))
                sb.Append(rune);
        }

        return sb.ToString();
    }

    /// <summary>Sets the cursor to an absolute string index, clamped to the value's bounds —
    /// what a mouse click resolves to via <see cref="TextInput.HitTest"/>. A click also ends any selection.</summary>
    public TextInputState MoveCursorTo(int index) => new(Value, ClampToTextElementBoundary(Value, index));

    private TextInputState InsertAtCursor(string text)
    {
        var cursor = ClampToTextElementBoundary(Value, Cursor);
        return new TextInputState(Value.Insert(cursor, text), cursor + text.Length);
    }

    private TextInputState MoveTo(bool extend, int target)
    {
        var cursor = ClampToTextElementBoundary(Value, Cursor);
        var anchor = extend ? (int?)(Anchor ?? cursor) : null;
        return new TextInputState(Value, target) { Anchor = anchor };
    }

    private TextInputState Collapse(int at) => new(Value, at);

    internal static int ClampToTextElementBoundary(string value, int index)
    {
        index = Math.Clamp(index, 0, value.Length);
        var starts = StringInfo.ParseCombiningCharacters(value);
        if (starts.Length == 0)
            return 0;

        var closest = 0;
        foreach (var start in starts)
        {
            if (start > index)
                break;
            closest = start;
        }

        return index == value.Length ? value.Length : closest;
    }

    internal static int PreviousTextElementBoundary(string value, int cursor)
    {
        cursor = ClampToTextElementBoundary(value, cursor);
        var previous = 0;
        foreach (var start in StringInfo.ParseCombiningCharacters(value))
        {
            if (start >= cursor)
                break;
            previous = start;
        }

        return previous;
    }

    internal static int NextTextElementBoundary(string value, int cursor)
    {
        cursor = ClampToTextElementBoundary(value, cursor);
        foreach (var start in StringInfo.ParseCombiningCharacters(value))
        {
            if (start > cursor)
                return start;
        }

        return value.Length;
    }
}

public sealed class TextInput(TextInputState state, Style style, Style cursorStyle) : IWidget
{
    public void Render(Rect area, CellBuffer buffer)
    {
        if (area.Width <= 0 || area.Height <= 0)
            return;

        var cursor = TextInputState.Empty with { Value = state.Value, Cursor = state.Cursor };
        cursor = cursor.MoveCursorTo(cursor.Cursor);
        var offset = ComputeScrollOffset(state.Value, cursor.Cursor, area.Width);
        var visible = offset < state.Value.Length ? state.Value[offset..] : string.Empty;
        buffer.SetText(area.X, area.Y, visible, style, area.Width);

        // The selection is drawn in reverse video, from its first column to its last column on screen.
        var (selectionStart, selectionEnd) = state.SelectionRange;
        if (selectionEnd > selectionStart && selectionEnd > offset && area.Y >= 0 && area.Y < buffer.Height)
        {
            var from = Math.Max(selectionStart, offset);
            var startColumn = area.X + TextWidth.MeasureText(state.Value[offset..from]);
            var endColumn = Math.Min(area.X + TextWidth.MeasureText(state.Value[offset..selectionEnd]), Math.Min(area.Right, buffer.Width));
            for (var x = startColumn; x < endColumn; x++)
                buffer[x, area.Y] = buffer[x, area.Y] with { Style = buffer[x, area.Y].Style.WithReverse() };
        }

        var cursorColumn = area.X + TextWidth.MeasureText(state.Value[offset..cursor.Cursor]);
        if (cursorColumn < area.X || cursorColumn >= area.Right || cursorColumn >= buffer.Width || area.Y < 0 || area.Y >= buffer.Height)
            return;

        var underCursor = buffer[cursorColumn, area.Y];
        buffer.SetCell(cursorColumn, area.Y, underCursor.Rune, cursorStyle);
    }

    /// <summary>Maps a click's absolute buffer X coordinate (same coordinate space as
    /// <paramref name="area"/>) to the string index it lands on — accounts for horizontal
    /// scroll exactly as <see cref="Render"/> does, via the same <see cref="ComputeScrollOffset"/>,
    /// so a click always lands where it visually appears to.</summary>
    public static int HitTest(Rect area, TextInputState state, int clickX)
    {
        if (area.Width <= 0)
            return state.Cursor;

        state = state.MoveCursorTo(state.Cursor);
        var offset = ComputeScrollOffset(state.Value, state.Cursor, area.Width);
        var column = Math.Clamp(clickX - area.X, 0, area.Width - 1);
        var targetWidth = 0;
        var elements = StringInfo.GetTextElementEnumerator(state.Value[offset..]);
        while (elements.MoveNext())
        {
            var text = elements.GetTextElement();
            var nextWidth = targetWidth + TextWidth.MeasureText(text);
            if (nextWidth > column)
                break;

            offset += text.Length;
            targetWidth = nextWidth;
        }

        return Math.Clamp(offset, 0, state.Value.Length);
    }

    /// <summary>Right-biased, stateless scroll: the window always shows as much of the string as
    /// fits ending at the cursor once the cursor would otherwise run off the right edge. Being a
    /// pure function of (value length, cursor, width) — no memory of a prior offset — is what
    /// lets Render and HitTest share it and always agree on what's actually on screen.</summary>
    private static int ComputeScrollOffset(string value, int cursor, int visibleWidth)
    {
        if (visibleWidth <= 0)
            return 0;

        cursor = Math.Clamp(cursor, 0, value.Length);
        // Element starts are computed once. Re-parsing the string for every element made this
        // quadratic on long input. Callers pass a cursor already clamped to an element boundary.
        var starts = StringInfo.ParseCombiningCharacters(value);
        var index = starts.Length - 1;
        var offset = cursor;
        var width = 0;
        while (offset > 0)
        {
            while (index >= 0 && starts[index] >= offset)
                index--;

            var previous = index >= 0 ? starts[index] : 0;
            var element = value[previous..offset];
            var elementWidth = TextWidth.MeasureText(element);
            if (width + elementWidth > visibleWidth - 1)
                break;

            width += elementWidth;
            offset = previous;
        }

        return offset;
    }
}
