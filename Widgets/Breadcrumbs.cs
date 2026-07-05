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

    /// <summary>Maps a click's X coordinate to the path segment it landed on (never a separator),
    /// or null if it missed every segment — walks the exact same left-to-right position
    /// bookkeeping <see cref="Render"/> uses, so a click always lands on what's actually drawn.
    /// Standard breadcrumb semantics: the caller navigates "up" to the clicked segment, i.e.
    /// truncates its own path/state to <c>index + 1</c> entries and discards everything after —
    /// this widget only reports which segment was clicked, not what "up" means for the caller.</summary>
    public static int? HitTest(Rect area, IReadOnlyList<string> path, string separator, int clickX)
    {
        if (area.Width <= 0 || path.Count == 0 || clickX < area.X || clickX >= area.Right)
            return null;

        var currentX = area.X;

        for (var i = 0; i < path.Count; i++)
        {
            if (currentX >= area.Right) break;

            var textWidth = TextWidth.MeasureText(path[i]);
            var remaining = area.Right - currentX;
            var drawnWidth = Math.Min(remaining, textWidth);

            if (clickX >= currentX && clickX < currentX + drawnWidth)
                return i;

            currentX += drawnWidth;

            if (i < path.Count - 1 && currentX < area.Right)
            {
                var sepWidth = TextWidth.MeasureText(separator);
                var sepRemaining = area.Right - currentX;
                currentX += Math.Min(sepRemaining, sepWidth);
            }
        }

        return null;
    }
}
