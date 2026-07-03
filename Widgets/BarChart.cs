namespace OpenTail.TUI.Widgets;

using System;
using System.Collections.Generic;
using System.Linq;
using OpenTail.TUI.Core;

public readonly record struct BarData(string Label, double Value);

public sealed class BarChart(
    IReadOnlyList<BarData> data,
    Style barStyle = default,
    Style labelStyle = default) : IWidget
{
    private static readonly char[] Blocks = { ' ', ' ', '▂', '▃', '▄', '▅', '▆', '▇', '█' };

    public void Render(Rect area, CellBuffer buffer)
    {
        if (area.Width <= 0 || area.Height <= 2 || data.Count == 0)
            return;

        double maxVal = data.Max(d => d.Value);
        if (maxVal <= 0) maxVal = 1; // avoid div by zero

        int barWidth = Math.Max(1, area.Width / data.Count);
        int maxBarHeight = area.Height - 1; // leave 1 row for labels

        for (int i = 0; i < data.Count; i++)
        {
            int x = area.X + (i * barWidth);
            if (x >= area.Right) break;

            var item = data[i];
            
            // Calculate height in eights of a cell
            double normalized = item.Value / maxVal;
            if (normalized < 0) normalized = 0;
            if (normalized > 1) normalized = 1;
            
            int totalEighths = (int)Math.Round(normalized * maxBarHeight * 8);

            // Draw from bottom up
            for (int yOffset = 0; yOffset < maxBarHeight; yOffset++)
            {
                int y = area.Bottom - 2 - yOffset; // -1 for label, -1 for base 0 index
                int cellEighths = totalEighths - (yOffset * 8);
                
                if (cellEighths <= 0) break;
                
                char block = cellEighths >= 8 ? Blocks[8] : Blocks[cellEighths];
                
                // Draw bar width (leave 1 space between bars if possible)
                int drawWidth = Math.Min(barWidth > 1 ? barWidth - 1 : 1, area.Right - x);
                for (int w = 0; w < drawWidth; w++)
                {
                    buffer.SetCell(x + w, y, new Rune(block), barStyle);
                }
            }

            // Draw label
            int lblWidth = Math.Min(barWidth, area.Right - x);
            buffer.SetText(x, area.Bottom - 1, item.Label, labelStyle, lblWidth);
        }
    }
}
