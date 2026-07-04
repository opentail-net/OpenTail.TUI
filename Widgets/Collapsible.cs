namespace OpenTail.TUI.Widgets;

using System;
using OpenTail.TUI.Core;

/// <summary>A single-line header with an expand/collapse indicator; when expanded, renders
/// <paramref name="content"/> in the remaining rows below the header. The caller owns the
/// expanded/collapsed flag (and any content-height bookkeeping) — this widget just paints
/// what it's told, consistent with every other widget being a stateless renderer.</summary>
public sealed class Collapsible(
    string title,
    bool expanded,
    IWidget? content = null,
    Style titleStyle = default,
    Style? indicatorStyle = null) : IWidget
{
    public const int HeaderHeight = 1;

    public void Render(Rect area, CellBuffer buffer)
    {
        if (area.Width <= 0 || area.Height <= 0)
            return;

        var iStyle = indicatorStyle ?? titleStyle;
        var indicator = expanded ? '▼' : '▶';
        buffer.SetCell(area.X, area.Y, new Rune(indicator), iStyle);

        var text = " " + title;
        var remaining = area.Width - 1;
        if (remaining > 0)
            buffer.SetText(area.X + 1, area.Y, text, titleStyle, remaining);

        if (!expanded || content is null)
            return;

        var (_, body) = area.SplitRows(HeaderHeight);
        if (body.Height > 0)
            content.Render(body, buffer);
    }
}
