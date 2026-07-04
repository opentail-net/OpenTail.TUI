namespace OpenTail.TUI.Widgets;

using System;
using OpenTail.TUI.Core;

public sealed class ToggleSwitch(
    bool isOn,
    Style offStyle = default,
    Style? onStyle = null) : IWidget
{
    public void Render(Rect area, CellBuffer buffer)
    {
        if (area.Width < 7 || area.Height <= 0)
            return;

        var activeStyle = onStyle ?? offStyle.WithForeground(Color.Green).WithBold();
        
        string text = isOn ? "[ ON  ]" : "[ OFF ]";
        var style = isOn ? activeStyle : offStyle;

        buffer.SetText(area.X, area.Y, text, style, area.Width);
    }
}
