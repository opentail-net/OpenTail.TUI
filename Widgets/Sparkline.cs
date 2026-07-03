namespace OpenTail.TUI.Widgets;

using System;
using System.Collections.Generic;
using System.Linq;
using OpenTail.TUI.Core;

public sealed class Sparkline(
    IReadOnlyList<double> data,
    Style style = default,
    double? min = null,
    double? max = null) : IWidget
{
    private static readonly char[] Blocks = { ' ', '▂', '▃', '▄', '▅', '▆', '▇', '█' };

    public void Render(Rect area, CellBuffer buffer)
    {
        if (area.Width <= 0 || area.Height <= 0 || data.Count == 0)
            return;

        var actualMin = min ?? (data.Count > 0 ? data.Min() : 0);
        var actualMax = max ?? (data.Count > 0 ? data.Max() : 0);
        var range = actualMax - actualMin;
        if (range <= 0) range = 1;

        // Take up to area.Width data points (from the end if there are more)
        var count = Math.Min(data.Count, area.Width);
        var offset = data.Count - count;

        for (int i = 0; i < count; i++)
        {
            var value = data[offset + i];
            var normalized = (value - actualMin) / range;
            
            if (normalized < 0) normalized = 0;
            if (normalized > 1) normalized = 1;

            var blockIndex = (int)Math.Round(normalized * (Blocks.Length - 1));
            buffer.SetCell(area.X + i, area.Y, new Rune(Blocks[blockIndex]), style);
        }
    }
}
