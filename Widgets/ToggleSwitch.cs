namespace OpenTail.TUI.Widgets;

using System;
using OpenTail.TUI.Core;
using OpenTail.TUI.Runtime;

public readonly record struct ToggleSwitchState(bool IsOn)
{
    public ToggleSwitchState HandleKey(KeyMsg key)
    {
        if (key.Key == ConsoleKey.Spacebar || key.Key == ConsoleKey.Enter)
            return this with { IsOn = !IsOn };

        return this;
    }

    public ToggleSwitchState HandleMouse(MouseMsg mouse, Rect area)
    {
        if (mouse.Button == MouseButton.Left && ToggleSwitch.HitTest(area, mouse.X, mouse.Y))
            return this with { IsOn = !IsOn };

        return this;
    }
}

public sealed class ToggleSwitch(
    ToggleSwitchState state,
    Style offStyle = default,
    Style? onStyle = null) : IWidget
{
    public void Render(Rect area, CellBuffer buffer)
    {
        if (area.Width < 7 || area.Height <= 0)
            return;

        var activeStyle = onStyle ?? offStyle.WithForeground(Color.Green).WithBold();
        
        string text = state.IsOn ? "[ ON  ]" : "[ OFF ]";
        var style = state.IsOn ? activeStyle : offStyle;

        buffer.SetText(area.X, area.Y, text, style, area.Width);
    }

    public static bool HitTest(Rect area, int clickX, int clickY)
    {
        if (area.Width < 7 || area.Height <= 0)
            return false;

        return clickY == area.Y && clickX >= area.X && clickX < area.X + 7;
    }
}
