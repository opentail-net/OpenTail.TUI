namespace OpenTail.TUI.Widgets;

using System;
using System.Collections.Generic;
using System.Linq;
using OpenTail.TUI.Core;

public static class DropdownOverlay
{
    public static void Draw(
        Rect anchor,
        IReadOnlyList<string> options,
        int hoverIndex,
        CellBuffer buffer,
        Style panelStyle,
        Style itemStyle,
        Style selectedItemStyle,
        int maxVisibleRows = 10)
    {
        if (options.Count == 0) return;

        var contentHeight = Math.Min(options.Count, maxVisibleRows);
        var height = contentHeight + 2; // +2 for panel borders
        
        // Find max width of options, bounding it safely if empty
        var maxContentWidth = options.Count > 0 ? options.Max(x => TextWidth.MeasureText(x)) : 0;
        var width = Math.Max(anchor.Width, maxContentWidth + 2); // +2 for panel borders

        // Try to draw below the anchor. If it clips bottom of terminal, draw above.
        var y = anchor.Bottom;
        if (y + height > buffer.Height && anchor.Y - height >= 0)
        {
            y = anchor.Y - height;
        }

        var rect = new Rect(anchor.X, y, width, height);

        var panel = new Panel(null, BorderType.Rounded, TitleAlignment.Left, panelStyle);
        panel.Render(rect, buffer);
        
        var innerRect = new Rect(rect.X + 1, rect.Y + 1, rect.Width - 2, rect.Height - 2);
        var listView = new ListView(options, hoverIndex, itemStyle, selectedItemStyle);
        listView.Render(innerRect, buffer);
    }
}
