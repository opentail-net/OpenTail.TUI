namespace OpenTail.TUI.Widgets;

/// <summary>Pure editing-state transitions for a single-line text field — the same key-handling
/// logic FlightDeck's <c>FlightDeckInput.ReadTextOrBack</c> hand-rolls today, extracted so it's
/// reusable and unit-testable on its own.</summary>
public readonly record struct TextInputState(string Value, int Cursor)
{
    public static readonly TextInputState Empty = new(string.Empty, 0);

    public TextInputState HandleKey(KeyMsg key)
    {
        switch (key.Key)
        {
            case ConsoleKey.LeftArrow:
                return this with { Cursor = Math.Max(0, Cursor - 1) };

            case ConsoleKey.RightArrow:
                return this with { Cursor = Math.Min(Value.Length, Cursor + 1) };

            case ConsoleKey.Home:
                return this with { Cursor = 0 };

            case ConsoleKey.End:
                return this with { Cursor = Value.Length };

            case ConsoleKey.Backspace:
                return Cursor == 0
                    ? this
                    : new TextInputState(Value.Remove(Cursor - 1, 1), Cursor - 1);

            case ConsoleKey.Delete:
                return Cursor >= Value.Length
                    ? this
                    : this with { Value = Value.Remove(Cursor, 1) };

            default:
                if (char.IsControl(key.Char))
                    return this;

                var next = Value.Insert(Cursor, key.Char.ToString());
                return new TextInputState(next, Cursor + 1);
        }
    }

    /// <summary>Sets the cursor to an absolute string index, clamped to the value's bounds —
    /// what a mouse click resolves to via <see cref="TextInput.HitTest"/>.</summary>
    public TextInputState MoveCursorTo(int index) => this with { Cursor = Math.Clamp(index, 0, Value.Length) };
}

public sealed class TextInput(TextInputState state, Style style, Style cursorStyle) : IWidget
{
    public void Render(Rect area, CellBuffer buffer)
    {
        if (area.Width <= 0 || area.Height <= 0)
            return;

        var offset = ComputeScrollOffset(state.Value.Length, state.Cursor, area.Width);
        var visible = offset < state.Value.Length ? state.Value[offset..] : string.Empty;
        buffer.SetText(area.X, area.Y, visible, style, area.Width);

        var cursorColumn = area.X + (state.Cursor - offset);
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

        var offset = ComputeScrollOffset(state.Value.Length, state.Cursor, area.Width);
        var column = Math.Clamp(clickX - area.X, 0, area.Width - 1);
        return Math.Clamp(offset + column, 0, state.Value.Length);
    }

    /// <summary>Right-biased, stateless scroll: the window always shows as much of the string as
    /// fits ending at the cursor once the cursor would otherwise run off the right edge. Being a
    /// pure function of (value length, cursor, width) — no memory of a prior offset — is what
    /// lets Render and HitTest share it and always agree on what's actually on screen.</summary>
    private static int ComputeScrollOffset(int valueLength, int cursor, int visibleWidth)
    {
        if (visibleWidth <= 0)
            return 0;

        return Math.Max(0, cursor - visibleWidth + 1);
    }
}
