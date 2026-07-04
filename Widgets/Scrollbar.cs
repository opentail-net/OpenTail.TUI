namespace OpenTail.TUI.Widgets;

using System;
using OpenTail.TUI.Core;

public sealed class Scrollbar(
    int totalItems,
    int viewportSize,
    int currentScroll,
    Style style = default,
    Style? thumbStyle = null) : IWidget
{
    public void Render(Rect area, CellBuffer buffer)
    {
        if (area.Width <= 0 || area.Height <= 2 || totalItems <= 0)
            return;

        var tStyle = thumbStyle ?? style.WithReverse();

        int maxScroll = Math.Max(0, totalItems - viewportSize);
        if (maxScroll == 0) return;

        buffer.SetCell(area.X, area.Y, new Rune('▲'), style);
        buffer.SetCell(area.X, area.Bottom - 1, new Rune('▼'), style);

        int trackHeight = area.Height - 2;
        if (trackHeight <= 0) return;

        double scrollPercentage = Math.Clamp((double)currentScroll / maxScroll, 0, 1);
        int thumbPosition = (int)Math.Round(scrollPercentage * (trackHeight - 1));

        for (int y = 0; y < trackHeight; y++)
        {
            var cellStyle = y == thumbPosition ? tStyle : style;
            var rune = y == thumbPosition ? new Rune('█') : new Rune('│');
            buffer.SetCell(area.X, area.Y + 1 + y, rune, cellStyle);
        }
    }
}
