namespace OpenTail.TUI.Widgets;

using System;
using System.Collections.Generic;
using OpenTail.TUI.Core;

public sealed class Breadcrumbs(
    IReadOnlyList<string> path,
    Style defaultStyle = default,
    Style? activeStyle = null,
    Style? separatorStyle = null,
    string separator = " > ") : IWidget
{
    public void Render(Rect area, CellBuffer buffer)
    {
        if (area.Width <= 0 || area.Height <= 0 || path.Count == 0)
            return;

        var aStyle = activeStyle ?? defaultStyle.WithBold();
        var sStyle = separatorStyle ?? defaultStyle.WithDim();

        int currentX = area.X;

        for (int i = 0; i < path.Count; i++)
        {
            if (currentX >= area.Right) break;

            var style = i == path.Count - 1 ? aStyle : defaultStyle;
            var text = path[i];

            var textWidth = TextWidth.MeasureText(text);
            var remaining = area.Right - currentX;
            buffer.SetText(currentX, area.Y, text, style, remaining);
            currentX += Math.Min(remaining, textWidth);

            if (i < path.Count - 1 && currentX < area.Right)
            {
                var sepWidth = TextWidth.MeasureText(separator);
                var sepRemaining = area.Right - currentX;
                buffer.SetText(currentX, area.Y, separator, sStyle, sepRemaining);
                currentX += Math.Min(sepRemaining, sepWidth);
            }
        }
    }
}
