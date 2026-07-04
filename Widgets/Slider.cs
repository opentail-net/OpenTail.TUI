namespace OpenTail.TUI.Widgets;

using System;
using OpenTail.TUI.Core;

public sealed class Slider(
    double value,
    double min = 0.0,
    double max = 100.0,
    Style trackStyle = default,
    Style? thumbStyle = null) : IWidget
{
    public void Render(Rect area, CellBuffer buffer)
    {
        if (area.Width <= 0 || area.Height <= 0)
            return;

        var tStyle = thumbStyle ?? trackStyle.WithForeground(Color.Cyan);

        double range = max - min;
        if (range <= 0) range = 1;

        double normalized = (value - min) / range;
        normalized = Math.Clamp(normalized, 0, 1);

        int thumbPosition = (int)Math.Round(normalized * (area.Width - 1));

        for (int x = 0; x < area.Width; x++)
        {
            if (x == thumbPosition)
            {
                buffer.SetCell(area.X + x, area.Y, new Rune('●'), tStyle);
            }
            else
            {
                buffer.SetCell(area.X + x, area.Y, new Rune('─'), trackStyle);
            }
        }
    }

    public static double HitTest(Rect area, double min, double max, int clickX)
    {
        if (area.Width <= 1) return min;

        int relativeX = clickX - area.X;
        double normalized = (double)relativeX / (area.Width - 1);
        normalized = Math.Clamp(normalized, 0, 1);

        return min + (normalized * (max - min));
    }
}
