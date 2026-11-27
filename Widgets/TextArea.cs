namespace OpenTail.TUI.Widgets;

using System;
using OpenTail.TUI.Core;

/// <summary>Pure editing-state transitions for a multi-line text field, mirroring
/// <see cref="TextInputState"/> but adding vertical navigation and Enter-to-insert-newline.
/// Lines are delimited by <c>'\n'</c> within a single <see cref="Value"/> string rather than
/// an array, so the same text-element boundary helpers <see cref="TextInputState"/> already
/// has for Unicode-correct horizontal movement/editing can be reused as-is.</summary>
public readonly record struct TextAreaState(string Value, int Cursor)
{
    public static readonly TextAreaState Empty = new(string.Empty, 0);

    public TextAreaState HandleKey(KeyMsg key)
    {
        var cursor = TextInputState.ClampToTextElementBoundary(Value, Cursor);

        switch (key.Key)
        {
            case ConsoleKey.LeftArrow:
                return this with { Cursor = TextInputState.PreviousTextElementBoundary(Value, cursor) };

            case ConsoleKey.RightArrow:
                return this with { Cursor = TextInputState.NextTextElementBoundary(Value, cursor) };

            case ConsoleKey.UpArrow:
                return this with { Cursor = MoveVertical(Value, cursor, -1) };

            case ConsoleKey.DownArrow:
                return this with { Cursor = MoveVertical(Value, cursor, 1) };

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
                if (char.IsControl(key.Char))
                    return this;

                var inserted = Value.Insert(cursor, key.Char.ToString());
                return new TextAreaState(inserted, cursor + 1);
        }
    }

    public TextAreaState MoveCursorTo(int index) => this with { Cursor = TextInputState.ClampToTextElementBoundary(Value, index) };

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

    private static int MoveVertical(string value, int cursor, int delta)
    {
        var lineStart = LineStart(value, cursor);
        var column = cursor - lineStart;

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
        return Math.Min(targetLineStart + column, targetLineEnd);
    }
}

public sealed class TextArea(TextAreaState state, Style style, Style cursorStyle) : IWidget
{
    public void Render(Rect area, CellBuffer buffer)
    {
        if (area.Width <= 0 || area.Height <= 0)
            return;

        var cursor = TextInputState.ClampToTextElementBoundary(state.Value, state.Cursor);
        var lines = state.Value.Split('\n');
        var cursorLine = CountLinesBefore(state.Value, cursor);

        var (start, end) = ComputeVisibleRange(area.Height, lines.Length, cursorLine);

        for (var i = start; i < end; i++)
        {
            var row = area.Y + (i - start);
            buffer.SetText(area.X, row, lines[i], style, area.Width);
        }

        if (cursorLine < start || cursorLine >= end)
            return;

        var lineStart = TextAreaState.LineStart(state.Value, cursor);
        var cursorColumn = area.X + TextWidth.MeasureText(state.Value[lineStart..cursor]);
        var cursorRow = area.Y + (cursorLine - start);
        if (cursorColumn < area.X || cursorColumn >= area.Right || cursorColumn >= buffer.Width || cursorRow < 0 || cursorRow >= buffer.Height)
            return;

        var underCursor = buffer[cursorColumn, cursorRow];
        buffer.SetCell(cursorColumn, cursorRow, underCursor.Rune, cursorStyle);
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
