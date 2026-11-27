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
                // Indexed by display column. The second column of a two-column cluster is empty, because SetCluster drew
                // the cluster over it already.
                var column = columns[x - textStart];
                if (column.Length > 0)
                    buffer.SetCluster(x, area.Y, column, style.WithReverse());
            }
            else
            {
                buffer.SetCell(x, area.Y, new Rune('█'), style);
            }
        }
    }

    /// <summary>One entry per display column of <paramref name="text"/>, counted by grapheme cluster. A cluster that takes
    /// two columns is followed by an empty entry for its second column. A cluster with no width takes no column.</summary>
    private static List<string> ColumnsOf(string text)
    {
        var columns = new List<string>();
        foreach (var cluster in TextWidth.Clusters(text))
        {
            var width = TextWidth.ClusterWidth(cluster);
            if (width == 0)
                continue;

            columns.Add(cluster);
            if (width == 2)
                columns.Add(string.Empty);
        }

        return columns;
    }
}
