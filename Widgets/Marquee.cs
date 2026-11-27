namespace OpenTail.TUI.Widgets;

using System;
using System.Text;
using OpenTail.TUI.Core;

public sealed class Marquee(
    string text,
    double phase = 0,
    Style style = default) : IWidget
{
    public void Render(Rect area, CellBuffer buffer)
    {
        if (area.Width <= 0 || area.Height <= 0 || string.IsNullOrEmpty(text))
            return;

        var textWidth = TextWidth.MeasureText(text);
        if (textWidth <= area.Width)
        {
            buffer.SetText(area.X, area.Y, text, style, area.Width);
            return;
        }
        
        int offset = (int)Math.Floor(phase) % (textWidth + 5); 
        
        string gap = "     ";
        string scrolledText = text + gap + text; 
        
        int currentX = area.X;
        int currentOffset = 0;
        
        foreach (var rune in scrolledText.EnumerateRunes())
        {
            if (currentX >= area.Right) break;
            
            var width = TextWidth.RuneWidth(rune);
            if (width == 0) continue;

            if (currentOffset >= offset)
            {
                // A wide glyph with only one column left would be drawn across the area's edge.
                if (width == 2 && currentX + 1 >= area.Right) break;

                buffer.SetCell(currentX, area.Y, rune, style);
                if (width == 2 && currentX + 1 < area.Right)
                {
                    buffer.SetCell(currentX + 1, area.Y, TextWidth.WideContinuation, style);
                }
                currentX += width;
            }
            
            currentOffset += width;
        }
    }
}
