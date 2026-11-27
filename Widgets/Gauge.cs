namespace OpenTail.TUI.Widgets;

using System;
using System.Collections.Generic;
using OpenTail.TUI.Core;

/// <summary>A single-row percentage bar with its label drawn centered and in reverse video
/// directly on top of the fill (ratatui's gauge look) — distinct from <see cref="ProgressBar"/>,
/// which draws its label beside/over the bar without inverting it.</summary>
public sealed class Gauge(double fraction, Style filledStyle, Style emptyStyle, string? label = null) : IWidget
{
    public void Render(Rect area, CellBuffer buffer)
    {
        if (area.Width <= 0 || area.Height <= 0)
            return;

        var clamped = Math.Clamp(fraction, 0, 1);
        var filled = (int)Math.Round(clamped * area.Width);

        var text = label ?? $"{(int)Math.Round(clamped * 100)}%";
        var columns = ColumnsOf(text);
        var textWidth = columns.Count;
        var textStart = textWidth <= area.Width ? area.X + ((area.Width - textWidth) / 2) : -1;

        for (var i = 0; i < area.Width; i++)
        {
            var x = area.X + i;
            var style = i < filled ? filledStyle : emptyStyle;

            if (textStart >= 0 && x >= textStart && x < textStart + textWidth)
            {
                // Index by display column, not by string index: a double-width character takes two
                // columns but one char, so string indexing ran past the end of the label.
                buffer.SetCell(x, area.Y, columns[x - textStart], style.WithReverse());
            }
            else
            {
                buffer.SetCell(x, area.Y, new Rune('█'), style);
            }
        }
    }

    /// <summary>One entry per display column of <paramref name="text"/>. A wide rune takes its
    /// rune followed by a continuation marker; zero-width runes take no column.</summary>
    private static List<Rune> ColumnsOf(string text)
    {
        var columns = new List<Rune>(text.Length);
        foreach (var rune in text.EnumerateRunes())
        {
            var width = TextWidth.RuneWidth(rune);
            if (width == 0)
                continue;

            columns.Add(rune);
            if (width == 2)
                columns.Add(TextWidth.WideContinuation);
        }

        return columns;
    }
}
