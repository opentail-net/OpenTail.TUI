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

        var rect = ComputeRect(anchor, options, buffer.Width, buffer.Height, maxVisibleRows);

        var panel = new Panel(null, BorderType.Rounded, TitleAlignment.Left, panelStyle);
        panel.Render(rect, buffer);

        var innerRect = Panel.Inner(rect);
        var listView = new ListView(options, hoverIndex, itemStyle, selectedItemStyle);
        listView.Render(innerRect, buffer);
    }

    /// <summary>Maps a click to the option index it landed on, or null if the click missed the
    /// panel entirely — computed from the exact same <see cref="ComputeRect"/> <see cref="Draw"/>
    /// uses, so a click always resolves against what's actually on screen (same anchor/buffer
    /// size the caller last drew with).</summary>
    public static int? HitTest(
        Rect anchor,
        IReadOnlyList<string> options,
        int hoverIndex,
        int bufferWidth,
        int bufferHeight,
        int clickX,
        int clickY,
        int maxVisibleRows = 10)
    {
        if (options.Count == 0) return null;

        var rect = ComputeRect(anchor, options, bufferWidth, bufferHeight, maxVisibleRows);
        var innerRect = Panel.Inner(rect);
        return ListView.HitTest(innerRect, options.Count, hoverIndex, clickY) is { } index &&
               clickX >= innerRect.X && clickX < innerRect.Right
            ? index
            : null;
    }

    private static Rect ComputeRect(Rect anchor, IReadOnlyList<string> options, int bufferWidth, int bufferHeight, int maxVisibleRows)
    {
        var contentHeight = Math.Min(options.Count, maxVisibleRows);
        var height = contentHeight + 2; // +2 for panel borders

        // Find max width of options, bounding it safely if empty
        var maxContentWidth = options.Count > 0 ? options.Max(x => TextWidth.MeasureText(x)) : 0;
        var width = Math.Max(anchor.Width, maxContentWidth + 2); // +2 for panel borders

        // Try to draw below the anchor. If it clips bottom of terminal, draw above.
        var y = anchor.Bottom;
        if (y + height > bufferHeight && anchor.Y - height >= 0)
        {
            y = anchor.Y - height;
        }

        // Same idea horizontally: a wide options list can extend past the anchor's own width
        // (see maxContentWidth above), so left-anchoring alone can run it off the right edge —
        // shift left just enough to stay on screen, same as a native OS dropdown would.
        var x = Math.Max(0, Math.Min(anchor.X, bufferWidth - width));

        return new Rect(x, y, width, height);
    }
}
