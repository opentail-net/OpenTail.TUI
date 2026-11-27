namespace OpenTail.TUI.Widgets;

using System;
using System.Text;
using OpenTail.TUI.Core;

public sealed class RainbowText(
    string text,
    double phase = 0,
    double spread = 10.0,
    Style style = default) : IWidget
{
    public void Render(Rect area, CellBuffer buffer)
    {
        if (area.Width <= 0 || area.Height <= 0 || string.IsNullOrEmpty(text))
            return;

        int currentX = area.X;
        int i = 0;
        foreach (var rune in text.EnumerateRunes())
        {
            if (currentX >= area.Right) break;
            
            var width = TextWidth.RuneWidth(rune);
            if (width == 0) continue;

            // A wide glyph needs two columns. With only one left it would be drawn across the area's edge.
            if (width == 2 && currentX + 1 >= area.Right) break;

            double h = (phase + (i * spread)) % 360;
            var color = VisualEffects.HsvToRgb(h, 1.0, 1.0);
            var cellStyle = style.WithForeground(color);

            buffer.SetCell(currentX, area.Y, rune, cellStyle);
            if (width == 2 && currentX + 1 < area.Right)
            {
                buffer.SetCell(currentX + 1, area.Y, TextWidth.WideContinuation, cellStyle);
            }

            currentX += width;
            i++;
        }
    }
}
