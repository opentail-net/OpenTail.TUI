namespace OpenTail.TUI.Widgets;

using System;
using System.Collections.Generic;
using OpenTail.TUI.Core;
using OpenTail.TUI.Runtime;

public readonly record struct Shortcut(ConsoleKey Key, string Label, string Action, char Char = '\0');

/// <summary>Where a bar sits relative to the live viewport, resolved fresh on each side
/// (buffer size when drawing, mouse-carried size when hit-testing) so it stays correct
/// across resizes — the render loop is decoupled from input, so a stored Rect can go stale.</summary>
public readonly record struct BarPlacement(int LeftInset = 0, int RightInset = 0, int BottomOffset = 0);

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

/// <summary>Stateful clickable shortcut bar: draws itself and turns a left-click on any
/// shortcut into the synthetic <see cref="KeyMsg"/> that shortcut stands for — collapsing
/// the render / hit-test / char-remap / re-inject boilerplate that screens otherwise hand-roll.
/// The rect is derived once (from <see cref="BarPlacement"/>) and resolved against live
/// dimensions on each call, so clicks land correctly even mid-resize.</summary>
public sealed class ClickableShortcutBar(Theme theme, BarPlacement placement = default)
{
    private IReadOnlyList<Shortcut> _last = [];

    private Rect Resolve(int width, int height) =>
        new(placement.LeftInset,
            height - 1 - placement.BottomOffset,
            Math.Max(0, width - placement.LeftInset - placement.RightInset),
            1);

    /// <summary>Draw the bar along the placement edge and remember the shortcut set for hit-testing.</summary>
    public void Render(CellBuffer buffer, IReadOnlyList<Shortcut> shortcuts)
    {
        _last = shortcuts;
        new ShortcutBar(shortcuts, theme).Render(Resolve(buffer.Width, buffer.Height), buffer);
    }

    /// <summary>If <paramref name="mouse"/> is a left-click on a shortcut, the synthetic key it
    /// represents; otherwise null. Uses the mouse event's live viewport size, never a stored one.</summary>
    public KeyMsg? OnMouse(MouseMsg mouse)
    {
        if (mouse.Button != MouseButton.Left) return null;
        var area = Resolve(mouse.TerminalWidth, mouse.TerminalHeight);
        if (ShortcutBar.HitTest(area, _last, mouse.X, mouse.Y) is not { } key) return null;
        return new KeyMsg(key, CharFor(key), false, false, false);
    }

    private char CharFor(ConsoleKey key)
    {
        foreach (var sc in _last)
            if (sc.Key == key)
                return sc.Char != '\0' ? sc.Char : DeriveChar(key);
        return '\0';
    }

    private static char DeriveChar(ConsoleKey key) => key switch
    {
        >= ConsoleKey.A and <= ConsoleKey.Z => (char)('a' + (key - ConsoleKey.A)),
        >= ConsoleKey.D0 and <= ConsoleKey.D9 => (char)('0' + (key - ConsoleKey.D0)),
        _ => '\0',
    };
}
