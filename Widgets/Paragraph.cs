namespace OpenTail.TUI.Widgets;

using System;
using System.Collections.Generic;
using System.Text;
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

                if (overflow == TextOverflow.Ellipsis)
                {
                    // The caller asked for truncation: the word is cut to one row with an ellipsis.
                    buffer.SetText(currentX, currentY, word, style, area.Width, overflow);
                    currentY++;
                    currentX = area.X;
                    continue;
                }

                // A word wider than the area is split across rows by display width, so no characters are lost.
                // Text without spaces (CJK, long identifiers, URLs) used to be cut at the edge.
                var chunks = HardWrap(word, area.Width);
                if (chunks.Count == 0)
                    continue;

                for (var c = 0; c < chunks.Count && currentY < area.Bottom; c++)
                {
                    buffer.SetText(area.X, currentY, chunks[c], style, area.Width);
                    if (c < chunks.Count - 1)
                        currentY++;
                }

                if (currentY >= area.Bottom) break;

                // The last piece stays on its row, so the next word can follow it.
                currentX = area.X + TextWidth.MeasureText(chunks[^1]);
                if (currentX < area.Right)
                {
                    buffer.SetCell(currentX, currentY, new Rune(' '), style);
                    currentX++;
                }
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

    /// <summary>Splits <paramref name="word"/> into pieces no wider than <paramref name="width"/> columns.
    /// Zero-width runes stay with the piece they follow. A wide rune that could never fit (width 1) is dropped.</summary>
    private static List<string> HardWrap(string word, int width)
    {
        var pieces = new List<string>();
        var current = new StringBuilder();
        var used = 0;

        foreach (var rune in word.EnumerateRunes())
        {
            var runeWidth = TextWidth.RuneWidth(rune);
            if (runeWidth == 0)
            {
                current.Append(rune);
                continue;
            }

            if (runeWidth > width)
                continue;

            if (used + runeWidth > width)
            {
                pieces.Add(current.ToString());
                current.Clear();
                used = 0;
            }

            current.Append(rune);
            used += runeWidth;
        }

        if (current.Length > 0)
            pieces.Add(current.ToString());

        return pieces;
    }
}
