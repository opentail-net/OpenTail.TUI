namespace OpenTail.TUI.Widgets;

using System;
using System.Collections.Generic;
using OpenTail.TUI.Core;

public sealed class Tabs(
    IReadOnlyList<string> titles,
    int activeIndex,
    Style defaultStyle = default,
    Style? activeStyle = null,
    string divider = " │ ") : IWidget
{
    public void Render(Rect area, CellBuffer buffer)
    {
        if (area.Width <= 0 || area.Height <= 0 || titles.Count == 0)
            return;

        var highlightStyle = activeStyle ?? defaultStyle.WithReverse();
        var dividerStyle = defaultStyle.WithDim();

        int x = area.X;
        for (int i = 0; i < titles.Count; i++)
        {
            if (x >= area.Right) break;

            var title = titles[i];
            var style = i == activeIndex ? highlightStyle : defaultStyle;

            var titleWidth = TextWidth.MeasureText(title);
            var remaining = area.Right - x;
            buffer.SetText(x, area.Y, title, style, remaining);
            x += Math.Min(remaining, titleWidth);

            if (i < titles.Count - 1 && x < area.Right)
            {
                var divWidth = TextWidth.MeasureText(divider);
                var divRemaining = area.Right - x;
                buffer.SetText(x, area.Y, divider, dividerStyle, divRemaining);
                x += Math.Min(divRemaining, divWidth);
            }
        }
    }

    /// <summary>The tab a click lands on, or null for a divider, empty space or a click off the row. Walks the
    /// same positions as <see cref="Render"/>, so a click always hits the title that is drawn there. Pass the
    /// same <paramref name="divider"/> the tabs were built with.</summary>
    public static int? HitTest(Rect area, IReadOnlyList<string> titles, int clickX, int clickY, string divider = " │ ")
    {
        if (area.Width <= 0 || area.Height <= 0 || titles.Count == 0)
            return null;
        if (clickY != area.Y || clickX < area.X || clickX >= area.Right)
            return null;

        var x = area.X;
        for (var i = 0; i < titles.Count; i++)
        {
            if (x >= area.Right) break;

            var titleWidth = TextWidth.MeasureText(titles[i]);
            var drawn = Math.Min(area.Right - x, titleWidth);
            if (clickX >= x && clickX < x + drawn)
                return i;
            x += drawn;

            if (i < titles.Count - 1 && x < area.Right)
            {
                var divWidth = TextWidth.MeasureText(divider);
                x += Math.Min(area.Right - x, divWidth);
            }
        }

        return null;
    }
}
