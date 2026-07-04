namespace OpenTail.TUI.Widgets;

using System;
using OpenTail.TUI.Core;

public sealed class DropdownButton(
    string label,
    string? selectedValue,
    bool isOpen,
    Style style,
    Style? openStyle = null) : IWidget
{
    public void Render(Rect area, CellBuffer buffer)
    {
        if (area.Width <= 0 || area.Height <= 0) return;

        var val = selectedValue ?? "Select...";
        var icon = isOpen ? '▲' : '▼';
        var text = $" {label}: {val} {icon} ";
        var st = isOpen ? (openStyle ?? style) : style;

        buffer.SetText(area.X, area.Y, text, st, area.Width);
    }
}
