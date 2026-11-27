namespace OpenTail.TUI.Widgets;

using System;
using OpenTail.TUI.Core;
using OpenTail.TUI.Runtime;

public readonly record struct NumberInputState(int Value, int Min = int.MinValue, int Max = int.MaxValue)
{
    public NumberInputState HandleKey(KeyMsg key)
    {
        // Computed in long: Value + 1 at int.MaxValue wrapped to int.MinValue.
        if (key.Key == ConsoleKey.UpArrow) return this with { Value = (int)Math.Min(Max, (long)Value + 1) };
        if (key.Key == ConsoleKey.DownArrow) return this with { Value = (int)Math.Max(Min, (long)Value - 1) };
        
        if (key.Key == ConsoleKey.Backspace) 
        {
            return this with { Value = Value / 10 };
        }
        
        // ASCII digits only: char.IsDigit also accepts other scripts, whose char codes give wrong values.
        if (key.Char is >= '0' and <= '9')
        {
            int digit = key.Char - '0';
            long nextValue = (long)Value * 10 + (Value < 0 ? -digit : digit);
            
            if (nextValue >= Min && nextValue <= Max)
                return this with { Value = (int)nextValue };
            else if (nextValue > Max)
                return this with { Value = Max };
            else if (nextValue < Min)
                return this with { Value = Min };
        }
        
        if (key.Char == '-' && Min < 0)
        {
            // Negating can leave the range (-100 becomes 100 when Max is 10), so the result is clamped.
            return this with { Value = (int)Math.Clamp(-(long)Value, Min, Max) };
        }
        
        return this;
    }
}

public sealed class NumberInput(NumberInputState state, Style style, Style cursorStyle, bool showCursor = true) : IWidget
{
    public void Render(Rect area, CellBuffer buffer)
    {
        if (area.Width <= 0 || area.Height <= 0)
            return;

        string text = state.Value.ToString();
        buffer.SetText(area.X, area.Y, text, style, area.Width);

        if (showCursor)
        {
            int cursorOffset = TextWidth.MeasureText(text);
            int cursorColumn = area.X + cursorOffset;

            if (cursorColumn >= area.X && cursorColumn < area.Right && cursorColumn < buffer.Width && area.Y >= 0 && area.Y < buffer.Height)
            {
                var underCursor = buffer[cursorColumn, area.Y];
                buffer.SetCell(cursorColumn, area.Y, underCursor.Rune, cursorStyle);
            }
        }
    }
}
