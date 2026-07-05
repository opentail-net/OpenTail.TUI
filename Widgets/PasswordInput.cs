namespace OpenTail.TUI.Widgets;

using System;
using OpenTail.TUI.Core;

public sealed class PasswordInput(TextInputState state, Style style, Style cursorStyle, char mask = '*') : IWidget
{
    public void Render(Rect area, CellBuffer buffer)
    {
        if (area.Width <= 0 || area.Height <= 0)
            return;

        int len = state.Value.Length;
        int offset = Math.Max(0, state.Cursor - area.Width + 1);
        int visibleLength = Math.Min(area.Width, len - offset);
        var rune = new Rune(mask);

        for (int i = 0; i < visibleLength; i++)
        {
            buffer.SetCell(area.X + i, area.Y, rune, style);
        }

        var cursorColumn = area.X + state.Cursor - offset;
        if (cursorColumn >= area.X && cursorColumn < area.Right && cursorColumn < buffer.Width && area.Y >= 0 && area.Y < buffer.Height)
        {
            var underCursor = buffer[cursorColumn, area.Y];
            buffer.SetCell(cursorColumn, area.Y, underCursor.Rune, cursorStyle);
        }
    }

    public static int HitTest(Rect area, TextInputState state, int clickX)
    {
        if (area.Width <= 0)
            return state.Cursor;

        int offset = Math.Max(0, state.Cursor - area.Width + 1);
        int column = Math.Clamp(clickX - area.X, 0, area.Width - 1);
        
        return Math.Clamp(offset + column, 0, state.Value.Length);
    }
}
