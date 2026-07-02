namespace OpenTail.TUI.Widgets;

using System;
using System.Collections.Generic;
using OpenTail.TUI.Core;

public sealed class LiveLog(
    IReadOnlyList<string> lines,
    Func<int, string, (string Text, Style Style)> formatter,
    string? pinnedBottomLine = null,
    Style? pinnedBottomStyle = null) : IWidget
{
    public void Render(Rect area, CellBuffer buffer)
    {
        if (area.Width <= 0 || area.Height <= 0)
            return;

        int ry = area.Y;
        int maxLog = area.Height;

        if (!string.IsNullOrEmpty(pinnedBottomLine))
        {
            maxLog--;
        }

        int startIdx = Math.Max(0, lines.Count - maxLog);
        for (int i = startIdx; i < lines.Count; i++)
        {
            var rawLine = lines[i];
            var (text, style) = formatter(i, rawLine);
            buffer.SetText(area.X, ry++, text, style, area.Width);
        }

        if (!string.IsNullOrEmpty(pinnedBottomLine))
        {
            var style = pinnedBottomStyle ?? Theme.Dark.Text;
            buffer.SetText(area.X, ry++, pinnedBottomLine, style, area.Width);
        }
    }
}
