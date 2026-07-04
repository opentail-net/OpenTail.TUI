namespace OpenTail.TUI.Widgets;

using System;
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
        var textWidth = TextWidth.MeasureText(text);
        var textStart = textWidth <= area.Width ? area.X + ((area.Width - textWidth) / 2) : -1;

        for (var i = 0; i < area.Width; i++)
        {
            var x = area.X + i;
            var style = i < filled ? filledStyle : emptyStyle;

            if (textStart >= 0 && x >= textStart && x < textStart + textWidth)
            {
                buffer.SetCell(x, area.Y, new Rune(text[x - textStart]), style.WithReverse());
            }
            else
            {
                buffer.SetCell(x, area.Y, new Rune('█'), style);
            }
        }
    }
}
