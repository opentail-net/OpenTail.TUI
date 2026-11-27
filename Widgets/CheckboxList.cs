namespace OpenTail.TUI.Widgets;

using System;
using System.Collections.Generic;
using OpenTail.TUI.Core;
using OpenTail.TUI.Runtime;

public readonly record struct CheckboxItem(string Label, bool IsChecked);

public readonly record struct CheckboxListState(IReadOnlyList<CheckboxItem> Items, int SelectedIndex = 0)
{
    public static readonly CheckboxListState Empty = new(Array.Empty<CheckboxItem>(), 0);

    // Items is null for a default(CheckboxListState), which is why every method checks it.
    public CheckboxListState HandleKey(KeyMsg key)
    {
        if (Items is null || Items.Count == 0)
            return this;

        if (key.Key == ConsoleKey.UpArrow)
            return this with { SelectedIndex = Math.Max(0, SelectedIndex - 1) };

        if (key.Key == ConsoleKey.DownArrow)
            return this with { SelectedIndex = Math.Min(Items.Count - 1, SelectedIndex + 1) };

        if (key.Key == ConsoleKey.Spacebar || key.Key == ConsoleKey.Enter)
            return ToggleItem(SelectedIndex);

        return this;
    }

    public CheckboxListState HandleMouse(MouseMsg mouse, Rect area)
    {
        if (mouse.Button != MouseButton.Left || Items is null || Items.Count == 0)
            return this;

        var clickedIndex = CheckboxList.HitTest(area, Items.Count, SelectedIndex, mouse.Y);
        if (clickedIndex.HasValue)
        {
            var newState = this with { SelectedIndex = clickedIndex.Value };
            return newState.ToggleItem(clickedIndex.Value);
        }

        return this;
    }

    private CheckboxListState ToggleItem(int index)
    {
        if (Items is null || index < 0 || index >= Items.Count)
            return this;

        var newItems = new CheckboxItem[Items.Count];
        for (int i = 0; i < Items.Count; i++)
            newItems[i] = Items[i];

        newItems[index] = newItems[index] with { IsChecked = !newItems[index].IsChecked };
        return this with { Items = newItems };
    }
}

public sealed class CheckboxList(
    CheckboxListState state, 
    Style itemStyle = default, 
    Style? selectedStyle = null,
    Style? checkedStyle = null) : IWidget
{
    public void Render(Rect area, CellBuffer buffer)
    {
        var items = state.Items;
        if (items == null || items.Count == 0 || area.Height <= 0 || area.Width <= 0)
            return;

        var actualSelectedStyle = selectedStyle ?? itemStyle.WithReverse();
        var actualCheckedStyle = checkedStyle ?? itemStyle;

        var (start, end) = ComputeVisibleRange(area, items.Count, state.SelectedIndex);
        for (var i = start; i < end; i++)
        {
            var row = area.Y + (i - start);
            var style = i == state.SelectedIndex ? actualSelectedStyle : itemStyle;
            var item = items[i];
            
            var box = item.IsChecked ? "[x]" : "[ ]";
            var checkStyle = item.IsChecked ? actualCheckedStyle : style;
            
            buffer.SetText(area.X, row, box, checkStyle, Math.Min(3, area.Width));
            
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
