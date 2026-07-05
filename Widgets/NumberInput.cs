namespace OpenTail.TUI.Widgets;

using System;
using OpenTail.TUI.Core;
using OpenTail.TUI.Runtime;

public readonly record struct NumberInputState(int Value, int Min = int.MinValue, int Max = int.MaxValue)
{
    public NumberInputState HandleKey(KeyMsg key)
    {
        if (key.Key == ConsoleKey.UpArrow) return this with { Value = Math.Min(Max, Value + 1) };
        if (key.Key == ConsoleKey.DownArrow) return this with { Value = Math.Max(Min, Value - 1) };
        
        if (key.Key == ConsoleKey.Backspace) 
        {
            return this with { Value = Value / 10 };
        }
        
        if (char.IsDigit(key.Char))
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
            return this with { Value = -Value };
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
