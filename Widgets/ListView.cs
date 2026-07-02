namespace OpenTail.TUI.Widgets;

/// <summary>Named ListView rather than List to avoid colliding with <see cref="System.Collections.Generic.List{T}"/>.</summary>
public sealed class ListView(IReadOnlyList<string> items, int selectedIndex, Style itemStyle, Style selectedStyle) : IWidget
{
    public void Render(Rect area, CellBuffer buffer)
    {
        if (items.Count == 0 || area.Height <= 0 || area.Width <= 0)
            return;

        var (start, end) = ComputeVisibleRange(area, items.Count, selectedIndex);
        for (var i = start; i < end; i++)
        {
            var row = area.Y + (i - start);
            var style = i == selectedIndex ? selectedStyle : itemStyle;
            buffer.SetText(area.X, row, items[i], style, area.Width);
        }
    }

    /// <summary>Given the same area/state <see cref="Render"/> was called with, returns which
    /// item index a click at <paramref name="clickY"/> corresponds to, or null if it lands
    /// outside the rendered rows. Shares <see cref="ComputeVisibleRange"/> with Render so
    /// hit-testing can never drift from what's actually drawn.</summary>
    public static int? HitTest(Rect area, int itemCount, int selectedIndex, int clickY)
    {
        if (itemCount == 0 || area.Height <= 0 || area.Width <= 0)
            return null;

        var (start, end) = ComputeVisibleRange(area, itemCount, selectedIndex);
        var index = start + (clickY - area.Y);
        return index >= start && index < end ? index : null;
    }

    private static (int Start, int End) ComputeVisibleRange(Rect area, int itemCount, int selectedIndex)
    {
        var visible = area.Height;
        var maxStart = Math.Max(0, itemCount - visible);
        var start = Math.Clamp(selectedIndex - (visible / 2), 0, maxStart);
        var end = Math.Min(itemCount, start + visible);
        return (start, end);
    }
}
