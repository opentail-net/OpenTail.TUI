namespace OpenTail.TUI.Widgets;

using System;
using OpenTail.TUI.Core;

/// <summary>Pure editing-state transitions for a multi-line text field, mirroring
/// <see cref="TextInputState"/> but adding vertical navigation and Enter-to-insert-newline.
/// Lines are delimited by <c>'\n'</c> within a single <see cref="Value"/> string rather than
/// an array, so the same text-element boundary helpers <see cref="TextInputState"/> already
/// has for Unicode-correct horizontal movement/editing can be reused as-is.</summary>
public record struct TextAreaState
{
    private string? _value;

    // The parameter names match the old positional record, so callers can still write Cursor: and Value:.
    public TextAreaState(string Value, int Cursor)
    {
        _value = Value;
        this.Cursor = Cursor;
    }

    /// <summary>The text. Null-safe: default(TextAreaState) reads as empty instead of throwing.</summary>
    public string Value
    {
        get => _value ?? string.Empty;
        init => _value = value;
    }

    public int Cursor { get; init; }

    /// <summary>The display column that Up and Down try to keep. It survives a run of vertical moves, so the cursor
    /// returns to its column after a shorter line. Any other key clears it.</summary>
    public int? PreferredColumn { get; init; }

    public static readonly TextAreaState Empty = new(string.Empty, 0);

    public TextAreaState HandleKey(KeyMsg key)
    {
        if (key.Key is ConsoleKey.UpArrow or ConsoleKey.DownArrow)
            return MoveVerticalKeepingColumn(key.Key == ConsoleKey.UpArrow ? -1 : 1);

        return HandleEdit(key) with { PreferredColumn = null };
    }

    private TextAreaState MoveVerticalKeepingColumn(int delta)
    {
        var value = Value;
        var cursor = TextInputState.ClampToTextElementBoundary(value, Cursor);

        // Measured in display columns, so a line of CJK text lines up with a line of Latin text.
        var column = PreferredColumn ?? TextWidth.MeasureText(value[LineStart(value, cursor)..cursor]);
        return this with { Cursor = MoveVertical(value, cursor, delta, column), PreferredColumn = column };
    }

    private TextAreaState HandleEdit(KeyMsg key)
    {
        var cursor = TextInputState.ClampToTextElementBoundary(Value, Cursor);

        switch (key.Key)
        {
            case ConsoleKey.LeftArrow:
                return this with { Cursor = TextInputState.PreviousTextElementBoundary(Value, cursor) };

            case ConsoleKey.RightArrow:
                return this with { Cursor = TextInputState.NextTextElementBoundary(Value, cursor) };

            case ConsoleKey.Home:
                return this with { Cursor = LineStart(Value, cursor) };

            case ConsoleKey.End:
                return this with { Cursor = LineEnd(Value, cursor) };

            case ConsoleKey.Enter:
                return new TextAreaState(Value.Insert(cursor, "\n"), cursor + 1);

            case ConsoleKey.Backspace:
                if (cursor == 0)
                    return this;

                var previous = TextInputState.PreviousTextElementBoundary(Value, cursor);
                return previous == cursor
                    ? this
                    : new TextAreaState(Value.Remove(previous, cursor - previous), previous);

            case ConsoleKey.Delete:
                if (cursor >= Value.Length)
                    return this;

                var next = TextInputState.NextTextElementBoundary(Value, cursor);
                return next == cursor
                    ? this
                    : new TextAreaState(Value.Remove(cursor, next - cursor), cursor);

            default:
                if (TextInputState.IsAltShortcut(key) || char.IsControl(key.Char))
                    return this;

                var inserted = Value.Insert(cursor, key.Char.ToString());
                return new TextAreaState(inserted, cursor + 1);
        }
    }

    /// <summary>Inserts pasted or typed text at the cursor. Line breaks are kept, and CRLF or CR become LF. Other control characters,
    /// except tab, and directional overrides are dropped.</summary>
    public TextAreaState Insert(string text)
    {
        var cleaned = ToMultiLine(text ?? string.Empty);
        if (cleaned.Length == 0)
            return this;

        var cursor = TextInputState.ClampToTextElementBoundary(Value, Cursor);
        return new TextAreaState(Value.Insert(cursor, cleaned), cursor + cleaned.Length);
    }

    internal static string ToMultiLine(string text)
    {
        var normalized = text.Replace("\r\n", "\n").Replace('\r', '\n');
        var sb = new StringBuilder(normalized.Length);
        foreach (var rune in normalized.EnumerateRunes())
        {
            if (rune.Value is 0x0A or 0x09)
                sb.Append(rune);
            else if (!Rune.IsControl(rune) && !TextWidth.IsDirectionalControl(rune))
                sb.Append(rune);
        }

        return sb.ToString();
    }

    /// <summary>Puts the cursor at <paramref name="index"/>, as a mouse click does. The remembered column is dropped too:
    /// it belongs to the position the cursor had before, so the next Up or Down starts from the new one.</summary>
    public TextAreaState MoveCursorTo(int index) =>
        this with { Cursor = TextInputState.ClampToTextElementBoundary(Value, index), PreferredColumn = null };

    /// <summary>Start index of the line containing <paramref name="cursor"/> — the position right
    /// after the preceding <c>'\n'</c>, or 0 for the first line.</summary>
    internal static int LineStart(string value, int cursor)
    {
        // At the very start of the text there is no preceding newline. Searching from index 0 would
        // match a newline at index 0 and return 1, which is past the cursor.
        cursor = Math.Clamp(cursor, 0, value.Length);
        if (cursor == 0)
            return 0;

        var start = value.LastIndexOf('\n', cursor - 1);
        return start < 0 ? 0 : start + 1;
    }

    /// <summary>End index (exclusive, before the <c>'\n'</c> if any) of the line containing <paramref name="cursor"/>.</summary>
    internal static int LineEnd(string value, int cursor)
    {
        cursor = Math.Clamp(cursor, 0, value.Length);
        var end = value.IndexOf('\n', cursor);
        return end < 0 ? value.Length : end;
    }

    private static int MoveVertical(string value, int cursor, int delta, int column)
    {
        var lineStart = LineStart(value, cursor);

        int targetLineStart;
        if (delta < 0)
        {
            if (lineStart == 0)
                return cursor;
            targetLineStart = LineStart(value, lineStart - 1);
        }
        else
        {
            var lineEnd = LineEnd(value, cursor);
            if (lineEnd >= value.Length)
                return cursor;
            targetLineStart = lineEnd + 1;
        }

        var targetLineEnd = LineEnd(value, targetLineStart);
        return IndexAtColumn(value, targetLineStart, targetLineEnd, column);
    }

    /// <summary>The boundary in the line that sits at, or just before, <paramref name="column"/> display columns from
    /// the line's start. A glyph that would cross the column is left for the next position.</summary>
    private static int IndexAtColumn(string value, int lineStart, int lineEnd, int column)
    {
        var line = value[lineStart..lineEnd];
        var width = 0;
        var index = lineStart;
        var elements = StringInfo.GetTextElementEnumerator(line);
        while (elements.MoveNext())
        {
            var element = elements.GetTextElement();
            var elementWidth = TextWidth.MeasureText(element);
            if (width + elementWidth > column)
                break;

            width += elementWidth;
            index += element.Length;
        }

        return index;
    }
}

public sealed class TextArea(TextAreaState state, Style style, Style cursorStyle) : IWidget
{
    public void Render(Rect area, CellBuffer buffer)
    {
        if (area.Width <= 0 || area.Height <= 0)
            return;

        var value = state.Value;
        var cursor = TextInputState.ClampToTextElementBoundary(value, state.Cursor);
        var lines = value.Split('\n');
        var cursorLine = CountLinesBefore(value, cursor);
        var lineStart = TextAreaState.LineStart(value, cursor);
        var cursorWidth = TextWidth.MeasureText(value[lineStart..cursor]);

        // All lines scroll sideways together so the cursor stays in view. A line longer than the area used to
        // clip at the edge, and the cursor vanished with it.
        var offset = Math.Max(0, cursorWidth - (area.Width - 1));

        var (start, end) = ComputeVisibleRange(area.Height, lines.Length, cursorLine);

        // A wide glyph straddling the offset is skipped whole, so a line can skip more columns than the offset. The cursor line's
        // skip is what the cursor column is measured from.
        var cursorSkipped = 0;
        for (var i = start; i < end; i++)
        {
            var row = area.Y + (i - start);
            var visible = SkipColumns(lines[i], offset, out var skipped);
            if (i == cursorLine)
                cursorSkipped = skipped;

            buffer.SetText(area.X, row, visible, style, area.Width);
        }

        if (cursorLine < start || cursorLine >= end)
            return;

        var cursorColumn = area.X + (cursorWidth - cursorSkipped);
        var cursorRow = area.Y + (cursorLine - start);
        if (cursorColumn < area.X || cursorColumn >= area.Right || cursorColumn >= buffer.Width || cursorRow < 0 || cursorRow >= buffer.Height)
            return;

        var underCursor = buffer[cursorColumn, cursorRow];
        buffer.SetCell(cursorColumn, cursorRow, underCursor.Rune, cursorStyle);
    }

    /// <summary>The text after its first <paramref name="columns"/> display columns. A wide glyph that straddles
    /// the cut is removed whole, so <paramref name="skipped"/> is the columns actually removed, which can be one more.</summary>
    private static string SkipColumns(string line, int columns, out int skipped)
    {
        skipped = 0;
        if (columns <= 0)
            return line;

        // Cut between grapheme clusters, so the visible text never starts in the middle of a joined emoji.
        var index = 0;
        while (index < line.Length && skipped < columns)
        {
            var length = TextWidth.NextClusterLength(line, index);
            skipped += TextWidth.ClusterWidth(line.AsSpan(index, length));
            index += length;
        }

        return index < line.Length ? line[index..] : string.Empty;
    }

    private static int CountLinesBefore(string value, int cursor)
    {
        var count = 0;
        for (var i = 0; i < cursor && i < value.Length; i++)
        {
            if (value[i] == '\n')
                count++;
        }

        return count;
    }

    private static (int Start, int End) ComputeVisibleRange(int height, int lineCount, int cursorLine)
    {
        var maxStart = Math.Max(0, lineCount - height);
        var start = Math.Clamp(cursorLine - (height / 2), 0, maxStart);
        var end = Math.Min(lineCount, start + height);
        return (start, end);
    }
}
