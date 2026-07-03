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
}
