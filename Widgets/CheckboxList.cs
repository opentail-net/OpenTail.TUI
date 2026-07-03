namespace OpenTail.TUI.Widgets;

using System;
using System.Collections.Generic;
using OpenTail.TUI.Core;

public readonly record struct CheckboxItem(string Label, bool IsChecked);

public sealed class CheckboxList(
    IReadOnlyList<CheckboxItem> items, 
    int selectedIndex, 
    Style itemStyle = default, 
    Style? selectedStyle = null,
    Style? checkedStyle = null) : IWidget
{
    public void Render(Rect area, CellBuffer buffer)
    {
        if (items.Count == 0 || area.Height <= 0 || area.Width <= 0)
            return;

        var actualSelectedStyle = selectedStyle ?? itemStyle.WithReverse();
        var actualCheckedStyle = checkedStyle ?? itemStyle;

        var (start, end) = ComputeVisibleRange(area, items.Count, selectedIndex);
        for (var i = start; i < end; i++)
        {
            var row = area.Y + (i - start);
            var style = i == selectedIndex ? actualSelectedStyle : itemStyle;
            var item = items[i];
            
            var box = item.IsChecked ? "[x]" : "[ ]";
            var checkStyle = item.IsChecked ? actualCheckedStyle : style;
            
            buffer.SetText(area.X, row, box, checkStyle, 3);
            
            var labelWidth = area.Width - 4;
            if (labelWidth > 0)
            {
                buffer.SetText(area.X + 4, row, item.Label, style, labelWidth);
            }
        }
    }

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
