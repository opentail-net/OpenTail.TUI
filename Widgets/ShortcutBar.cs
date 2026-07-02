namespace OpenTail.TUI.Widgets;

using System;
using System.Collections.Generic;
using OpenTail.TUI.Core;

public readonly record struct Shortcut(ConsoleKey Key, string Label, string Action);

public sealed class ShortcutBar(
    IReadOnlyList<Shortcut> shortcuts,
    Theme theme) : IWidget
{
    public void Render(Rect area, CellBuffer buffer)
    {
        if (area.Width <= 0 || area.Height <= 0 || shortcuts.Count == 0) return;
        
        int x = area.X;
        int y = area.Y;

        for (int i = 0; i < shortcuts.Count; i++)
        {
            var sc = shortcuts[i];
            
            buffer.SetText(x, y, "[ ", theme.Muted, area.Right - x);
            x += 2;
            
            buffer.SetText(x, y, sc.Label, theme.Accent, area.Right - x);
            x += TextWidth.MeasureText(sc.Label);
            
            buffer.SetText(x, y, " ] ", theme.Muted, area.Right - x);
            x += 3;
            
            buffer.SetText(x, y, sc.Action, theme.Text, area.Right - x);
            x += TextWidth.MeasureText(sc.Action);
            
            x += 3; // spacing between shortcuts
        }
    }

    public static ConsoleKey? HitTest(Rect area, IReadOnlyList<Shortcut> shortcuts, int mouseX, int mouseY)
    {
        if (mouseY != area.Y || mouseX < area.X || mouseX >= area.Right) return null;

        int x = area.X;
        for (int i = 0; i < shortcuts.Count; i++)
        {
            var sc = shortcuts[i];
            int labelW = TextWidth.MeasureText(sc.Label);
            int actionW = TextWidth.MeasureText(sc.Action);
            int totalW = 2 + labelW + 3 + actionW + 3;
            
            if (mouseX >= x && mouseX < x + totalW - 3)
            {
                return sc.Key;
            }
            
            x += totalW;
        }

        return null;
    }
}
