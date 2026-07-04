namespace OpenTail.TUI.Widgets;

using System;
using OpenTail.TUI.Core;

public sealed class Paragraph(
    string text,
    Style style = default,
    TextOverflow overflow = TextOverflow.Clip) : IWidget
{
    public void Render(Rect area, CellBuffer buffer)
    {
        if (area.Width <= 0 || area.Height <= 0 || string.IsNullOrEmpty(text))
            return;

        var words = text.Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        int currentX = area.X;
        int currentY = area.Y;

        foreach (var word in words)
        {
            if (currentY >= area.Bottom) break;

            int wordWidth = TextWidth.MeasureText(word);

            if (wordWidth > area.Width)
            {
                if (currentX > area.X)
                {
                    currentY++;
                    currentX = area.X;
                }
                if (currentY >= area.Bottom) break;

                buffer.SetText(currentX, currentY, word, style, area.Width, overflow);
                currentY++;
                currentX = area.X;
                continue;
            }

            if (currentX + wordWidth > area.Right)
            {
                currentY++;
                currentX = area.X;
            }

            if (currentY >= area.Bottom) break;

            buffer.SetText(currentX, currentY, word, style, wordWidth);
            currentX += wordWidth;

            if (currentX < area.Right)
            {
                buffer.SetCell(currentX, currentY, new Rune(' '), style);
                currentX++;
            }
        }
    }
}
